using Microsoft.AspNetCore.DataProtection;

namespace iExam.Modules.Identity.Application;

/// <summary>
/// The Super Admin console counterpart of <see cref="MfaTicketService"/>: a short-lived, data-protected
/// ticket that carries a platform admin login between the password step and the mandatory TOTP step. Its
/// own purpose string means a staff login ticket can never be replayed against the console (and vice versa).
/// </summary>
public sealed class PlatformLoginTicketService
{
    private const string Purpose = "iexam.console.mfa.login.v1";
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    private readonly ITimeLimitedDataProtector _protector;

    public PlatformLoginTicketService(IDataProtectionProvider provider)
        => _protector = provider.CreateProtector(Purpose).ToTimeLimitedDataProtector();

    /// <summary>Issue a ticket for a platform admin id, valid for <see cref="Lifetime"/>.</summary>
    public string Issue(long adminId)
        => _protector.Protect(adminId.ToString(System.Globalization.CultureInfo.InvariantCulture), Lifetime);

    /// <summary>Resolve a ticket to its platform admin id, or null if invalid, tampered or expired.</summary>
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
            return null;
        }
    }
}
