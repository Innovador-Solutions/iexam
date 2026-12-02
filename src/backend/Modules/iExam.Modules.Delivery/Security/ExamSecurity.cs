using System.Security.Cryptography;
using System.Text;

namespace iExam.Modules.Delivery.Security;

/// <summary>Options for exam credential/session cryptography. Pepper/signing key come from Key Vault in prod.</summary>
public sealed class ExamSecurityOptions
{
    public const string SectionName = "ExamSecurity";

    /// <summary>Pepper for exam-password HMAC. MUST be overridden from secret configuration in any real env.</summary>
    public string PasswordPepper { get; set; } = "dev-only-pepper-change-me";

    /// <summary>Signing key for exam session tokens.</summary>
    public string SessionSigningKey { get; set; } = "dev-only-session-key-change-me";
}

/// <summary>
/// Computes the exam-password verifier. Exam passwords are high-entropy CSPRNG secrets, so a fast keyed HMAC
/// (not a slow hash) is appropriate and avoids a 10k-login CPU spike. The pepper lives in Key Vault, so a DB
/// leak alone cannot verify guesses.
/// </summary>
public sealed class ExamPasswordHasher(ExamSecurityOptions options)
{
    public byte[] Hash(string password)
    {
        var key = Encoding.UTF8.GetBytes(options.PasswordPepper);
        return HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(password));
    }

    public bool Verify(string password, byte[] expected)
        => CryptographicOperations.FixedTimeEquals(Hash(password), expected);
}

/// <summary>Issues and validates opaque, signed exam-session tokens (stateless for the Phase-2 spike).</summary>
public sealed class ExamSessionTokenService(ExamSecurityOptions options)
{
    public string Issue(long candidateId, DateTimeOffset expiresUtc)
    {
        var payload = $"{candidateId}.{expiresUtc.ToUnixTimeSeconds()}";
        var sig = Sign(payload);
        return $"{payload}.{sig}";
    }

    public bool TryValidate(string token, out long candidateId)
    {
        candidateId = 0;
        var parts = token.Split('.');
        if (parts.Length != 3)
        {
            return false;
        }

        var payload = $"{parts[0]}.{parts[1]}";
        if (!CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(Sign(payload)), Encoding.UTF8.GetBytes(parts[2])))
        {
            return false;
        }

        if (!long.TryParse(parts[0], out candidateId) || !long.TryParse(parts[1], out var exp))
        {
            return false;
        }

        return DateTimeOffset.FromUnixTimeSeconds(exp) > DateTimeOffset.UtcNow;
    }

    private string Sign(string payload)
    {
        var key = Encoding.UTF8.GetBytes(options.SessionSigningKey);
        var mac = HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexStringLower(mac);
    }
}
