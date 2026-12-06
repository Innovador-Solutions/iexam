using Microsoft.AspNetCore.DataProtection;

namespace iExam.Modules.Identity.Application;

/// <summary>
/// Issues and validates the short-lived ticket that carries a staff login between the password step and the
/// second factor. The ticket is a data-protected, time-limited token binding a user id; it never leaves the
/// server as a session and cannot be forged or replayed after it expires. A ticket proves "this user passed
/// the password check moments ago" so the MFA step does not re-handle the password.
/// </summary>
public sealed class MfaTicketService
{
    // Bumping the purpose string invalidates every outstanding ticket (e.g. on a security change).
    private const string Purpose = "iexam.staff.mfa.login.v1";
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    private readonly ITimeLimitedDataProtector _protector;

    public MfaTicketService(IDataProtectionProvider provider)
        => _protector = provider.CreateProtector(Purpose).ToTimeLimitedDataProtector();

    /// <summary>Issue a ticket for <paramref name="userId"/>, valid for <see cref="Lifetime"/>.</summary>
    public string Issue(long userId)
        => _protector.Protect(userId.ToString(System.Globalization.CultureInfo.InvariantCulture), Lifetime);

    /// <summary>Resolve a ticket to its user id, or null if it is invalid, tampered or expired.</summary>
    public long? Resolve(string? ticket)
    {
        if (string.IsNullOrWhiteSpace(ticket))
        {
            return null;
        }

        try
        {
            var raw = _protector.Unprotect(ticket);
            return long.TryParse(raw, System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture, out var id) ? id : null;
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            // Expired, tampered, or produced by a different key/purpose.
            return null;
        }
    }
}
