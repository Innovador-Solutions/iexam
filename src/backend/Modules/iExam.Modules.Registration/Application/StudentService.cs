using iExam.Infrastructure.Audit;
using iExam.Infrastructure.Persistence;
using iExam.Infrastructure.Security;
using iExam.Modules.Registration.Domain;
using iExam.SharedKernel.Results;
using iExam.SharedKernel.Time;
using Microsoft.EntityFrameworkCore;

namespace iExam.Modules.Registration.Application;

public sealed record CreateStudentRequest
{
    public required long InstitutionId { get; init; }
    public required long CampusId { get; init; }
    public required string FullName { get; init; }
    public string? FatherName { get; init; }
    public DateOnly? DateOfBirth { get; init; }
    public string? Cnic { get; init; }
    public string? Email { get; init; }
    public string? Mobile { get; init; }
}

public sealed class StudentService(AppDbContext db, IClock clock, IAuditWriter audit, IPiiProtector pii)
{
    public async Task<Result<Guid>> CreateAsync(CreateStudentRequest request, CancellationToken ct = default)
    {
        byte[]? hash = null;
        byte[]? enc = null;
        if (!string.IsNullOrWhiteSpace(request.Cnic))
        {
            hash = pii.Hash(request.Cnic);
            enc = pii.Encrypt(request.Cnic);
            if (await db.Set<Student>().IgnoreQueryFilters().AnyAsync(s => s.NationalIdHash == hash, ct))
            {
                return Error.Conflict("student.duplicate_cnic", "A student with this CNIC/B-Form already exists.");
            }
        }

        var student = new Student
        {
            InstitutionId = request.InstitutionId,
            CampusId = request.CampusId,
            StudentNo = $"BOE-{clock.UtcNow:yy}-{Guid.CreateVersion7().ToString("n")[..8].ToUpperInvariant()}",
            FullName = request.FullName,
            FatherName = request.FatherName,
            DateOfBirth = request.DateOfBirth,
            NationalIdHash = hash,
            NationalIdEnc = enc,
            Email = request.Email,
            Mobile = request.Mobile,
            Status = StudentStatus.Active
        };
        db.Add(student);
        audit.Write("student.created", nameof(Student), student.PublicId.ToString(),
            after: new { student.StudentNo, student.FullName, student.InstitutionId });
        await db.SaveChangesAsync(ct);
        return student.PublicId;
    }
}
