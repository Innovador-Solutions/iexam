using iExam.Infrastructure.Audit;
using iExam.Infrastructure.Persistence;
using iExam.Infrastructure.Security;
using iExam.Modules.Registration.Domain;
using iExam.SharedKernel.Results;
using iExam.SharedKernel.Time;
using Microsoft.EntityFrameworkCore;

namespace iExam.Modules.Registration.Application;

public sealed record IssuedCredential(Guid RegistrationPublicId, string Password, DateTimeOffset ExpiresUtc);

/// <summary>
/// Issues and manages exam credentials. A new password is a CSPRNG secret, stored only as an HMAC verifier
/// plus an encrypted copy that is recoverable until the exam closes. The plaintext is returned to the caller
/// exactly once at issue (for delivery / slips); after that it can only be revealed via an audited call.
/// </summary>
public sealed class CredentialService(
    AppDbContext db, IClock clock, IAuditWriter audit, IExamCredentialProtector protector)
{
    public async Task<Result<IssuedCredential>> GenerateAsync(Guid registrationPublicId, CancellationToken ct = default)
    {
        var reg = await db.Set<ExamRegistration>().FirstOrDefaultAsync(r => r.PublicId == registrationPublicId, ct);
        if (reg is null)
        {
            return Error.NotFound("exam_registration.not_found", "Registration not found.");
        }

        if (reg.Status != ExamRegistrationStatus.Approved)
        {
            return Error.Conflict("exam_registration.not_approved", "Credentials are issued only for approved registrations.");
        }

        var expiresUtc = await ExamCloseAsync(reg.ExaminationId, ct);
        var password = protector.Generate();

        // Revoke any prior active credential (regenerate semantics).
        var prior = await db.Set<ExamCredential>().Where(c => c.RegistrationId == reg.Id && c.Status == CredentialStatus.Active).ToListAsync(ct);
        foreach (var p in prior)
        {
            p.Status = CredentialStatus.Revoked;
            p.SecretEnc = null;
        }

        db.Add(new ExamCredential
        {
            RegistrationId = reg.Id,
            SecretHmac = protector.Hmac(password),
            SecretEnc = protector.Encrypt(password),
            KeyVersion = protector.KeyVersion,
            IssuedAtUtc = clock.UtcNow,
            ExpiresUtc = expiresUtc,
            Status = CredentialStatus.Active
        });
        audit.Write("credential.issued", nameof(ExamCredential), reg.PublicId.ToString(),
            after: new { reg.ExaminationId, regenerated = prior.Count > 0 });
        await db.SaveChangesAsync(ct);

        return new IssuedCredential(reg.PublicId, password, expiresUtc);
    }

    /// <summary>Authorized reveal of the password (e.g. to print a sealed slip or resend). Always audited.</summary>
    public async Task<Result<string>> RevealAsync(Guid registrationPublicId, string reason, CancellationToken ct = default)
    {
        var reg = await db.Set<ExamRegistration>().FirstOrDefaultAsync(r => r.PublicId == registrationPublicId, ct);
        if (reg is null)
        {
            return Error.NotFound("exam_registration.not_found", "Registration not found.");
        }

        var cred = await db.Set<ExamCredential>()
            .Where(c => c.RegistrationId == reg.Id && c.Status == CredentialStatus.Active)
            .OrderByDescending(c => c.Id).FirstOrDefaultAsync(ct);
        if (cred is null)
        {
            return Error.NotFound("credential.not_found", "No active credential to reveal.");
        }

        if (cred.SecretEnc is null || cred.ExpiresUtc <= clock.UtcNow)
        {
            return Error.Conflict("credential.not_retrievable", "The credential can no longer be retrieved; regenerate it instead.");
        }

        var password = protector.Decrypt(cred.SecretEnc);
        audit.Write("credential.revealed", nameof(ExamCredential), reg.PublicId.ToString(), reason: reason);
        await db.SaveChangesAsync(ct);
        return password;
    }

    private async Task<DateTimeOffset> ExamCloseAsync(long examinationId, CancellationToken ct)
    {
        // Read the examination's window close without a cross-module entity reference.
        var close = await db.Database
            .SqlQuery<DateTimeOffset>($"SELECT WindowClosesUtc AS Value FROM exam.Examinations WHERE Id = {examinationId}")
            .FirstOrDefaultAsync(ct);
        return close == default ? clock.UtcNow.AddDays(1) : close;
    }
}
