using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;

namespace iExam.Infrastructure.Identity;

/// <summary>
/// RFC 6238 time-based one-time passwords (TOTP) with RFC 4648 Base32 keys, used for Super Admin MFA.
/// The staff console uses ASP.NET Core Identity's authenticator provider; the <see cref="PlatformAdmin"/>
/// store is deliberately outside Identity, so it carries its own small, self-contained, testable TOTP.
/// Defaults match every common authenticator app: HMAC-SHA1, 6 digits, 30-second step.
/// </summary>
public static class Totp
{
    private const int StepSeconds = 30;
    private const int Digits = 6;
    private static readonly char[] Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567".ToCharArray();

    /// <summary>Generates a new random Base32 authenticator key (160 bits, as recommended by RFC 4226).</summary>
    public static string GenerateKey()
        => Base32Encode(RandomNumberGenerator.GetBytes(20));

    /// <summary>Computes the TOTP for a given UTC instant. Exposed for testing against RFC 6238 vectors.</summary>
    public static string Compute(string base32Key, DateTimeOffset at, int digits = Digits, int stepSeconds = StepSeconds)
    {
        var counter = at.ToUnixTimeSeconds() / stepSeconds;
        return ComputeForCounter(Base32Decode(base32Key), counter, digits);
    }

    /// <summary>
    /// Verifies a user-entered code against the key at the given time, allowing a ±1 step window to tolerate
    /// clock skew and typing delay. Constant-time comparison per candidate step.
    /// </summary>
    public static bool Verify(string? base32Key, string? code, DateTimeOffset at, int window = 1, int digits = Digits, int stepSeconds = StepSeconds)
    {
        if (string.IsNullOrWhiteSpace(base32Key) || string.IsNullOrWhiteSpace(code))
        {
            return false;
        }

        var normalized = code.Replace(" ", string.Empty, StringComparison.Ordinal).Trim();
        if (normalized.Length != digits || !normalized.All(char.IsDigit))
        {
            return false;
        }

        byte[] key;
        try
        {
            key = Base32Decode(base32Key);
        }
        catch (FormatException)
        {
            return false;
        }

        var baseCounter = at.ToUnixTimeSeconds() / stepSeconds;
        var expected = Encoding.ASCII.GetBytes(normalized);
        var ok = false;
        for (var offset = -window; offset <= window; offset++)
        {
            var candidate = Encoding.ASCII.GetBytes(ComputeForCounter(key, baseCounter + offset, digits));
            // Evaluate every step (no early exit) and OR the result to avoid leaking which step matched via timing.
            ok |= CryptographicOperations.FixedTimeEquals(candidate, expected);
        }

        return ok;
    }

    /// <summary>Builds the otpauth:// URI an authenticator app consumes (also rendered as a QR code by the SPA).</summary>
    public static string BuildOtpauthUri(string issuer, string account, string base32Key)
        => string.Format(
            System.Globalization.CultureInfo.InvariantCulture,
            "otpauth://totp/{0}:{1}?secret={2}&issuer={0}&algorithm=SHA1&digits={3}&period={4}",
            UrlEncoder.Default.Encode(issuer),
            UrlEncoder.Default.Encode(account),
            base32Key,
            Digits,
            StepSeconds);

    /// <summary>Groups the Base32 key into lowercase 4-char blocks for easier manual entry.</summary>
    public static string FormatKeyForDisplay(string base32Key)
    {
        var sb = new StringBuilder();
        for (var i = 0; i < base32Key.Length; i += 4)
        {
            sb.Append(base32Key.AsSpan(i, Math.Min(4, base32Key.Length - i))).Append(' ');
        }

        return sb.ToString().Trim().ToLowerInvariant();
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Security", "CA5350:Do Not Use Weak Cryptographic Algorithms",
        Justification = "RFC 6238 TOTP is defined over HMAC-SHA1; every common authenticator app (Google " +
            "Authenticator, Authy, Microsoft Authenticator) requires it. SHA-1 here is a MAC primitive for a " +
            "short-lived 6-digit code, not a collision-sensitive digest.")]
    private static string ComputeForCounter(byte[] key, long counter, int digits)
    {
        Span<byte> message = stackalloc byte[8];
        System.Buffers.Binary.BinaryPrimitives.WriteInt64BigEndian(message, counter);

        Span<byte> hash = stackalloc byte[20];
        HMACSHA1.HashData(key, message, hash);

        var offset = hash[^1] & 0x0f;
        var binary =
            ((hash[offset] & 0x7f) << 24)
            | ((hash[offset + 1] & 0xff) << 16)
            | ((hash[offset + 2] & 0xff) << 8)
            | (hash[offset + 3] & 0xff);

        var otp = binary % (int)Math.Pow(10, digits);
        return otp.ToString(System.Globalization.CultureInfo.InvariantCulture).PadLeft(digits, '0');
    }

    private static string Base32Encode(ReadOnlySpan<byte> data)
    {
        var sb = new StringBuilder((data.Length * 8 + 4) / 5);
        int buffer = 0, bitsLeft = 0;
        foreach (var b in data)
        {
            buffer = (buffer << 8) | b;
            bitsLeft += 8;
            while (bitsLeft >= 5)
            {
                sb.Append(Base32Alphabet[(buffer >> (bitsLeft - 5)) & 0x1f]);
                bitsLeft -= 5;
            }
        }

        if (bitsLeft > 0)
        {
            sb.Append(Base32Alphabet[(buffer << (5 - bitsLeft)) & 0x1f]);
        }

        return sb.ToString();
    }

    private static byte[] Base32Decode(string input)
    {
        var clean = input.Replace(" ", string.Empty, StringComparison.Ordinal).TrimEnd('=').ToUpperInvariant();
        var output = new List<byte>(clean.Length * 5 / 8);
        int buffer = 0, bitsLeft = 0;
        foreach (var c in clean)
        {
            var val = Array.IndexOf(Base32Alphabet, c);
            if (val < 0)
            {
                throw new FormatException($"Invalid Base32 character '{c}'.");
            }

            buffer = (buffer << 5) | val;
            bitsLeft += 5;
            if (bitsLeft >= 8)
            {
                output.Add((byte)((buffer >> (bitsLeft - 8)) & 0xff));
                bitsLeft -= 8;
            }
        }

        return [.. output];
    }
}
