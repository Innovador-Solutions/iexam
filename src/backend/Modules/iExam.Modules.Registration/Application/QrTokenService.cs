using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using iExam.Infrastructure.Security;

namespace iExam.Modules.Registration.Application;

/// <summary>
/// Signs and verifies admit-card QR tokens. The QR carries an opaque, signed string (no PII) that resolves to
/// a registration only through this server-side check; only the token's hash is stored (docs §17/§18).
/// </summary>
public sealed class QrTokenService(IExamCredentialProtector protector)
{
    public sealed record IssuedToken(string Token, byte[] Hash);

    public IssuedToken Issue(long registrationId, int admitCardVersion)
    {
        var nonce = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(8));
        var payload = $"{registrationId}.{admitCardVersion}.{nonce}";
        var sig = Convert.ToHexStringLower(protector.Hmac(payload));
        var token = $"{payload}.{sig}";
        return new IssuedToken(token, SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    }

    public static byte[] HashOf(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));

    /// <summary>Validates the signature and returns the registration id, or null if the token is malformed/forged.</summary>
    public long? TryResolve(string token)
    {
        var parts = token.Split('.');
        if (parts.Length != 4)
        {
            return null;
        }

        var payload = $"{parts[0]}.{parts[1]}.{parts[2]}";
        var expected = Convert.ToHexStringLower(protector.Hmac(payload));
        if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(parts[3])))
        {
            return null;
        }

        return long.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var id) ? id : null;
    }
}
