using System.Security.Cryptography;
using System.Text;

namespace iExam.Infrastructure.Security;

public sealed class ExamCredentialOptions
{
    public const string SectionName = "ExamCredential";

    /// <summary>Pepper for the exam-password HMAC verifier. Override from Key Vault in any real environment.</summary>
    public string Pepper { get; set; } = "dev-only-exam-credential-pepper-change-me";

    /// <summary>Key for the retrievable (envelope) encryption of the password until the exam closes.</summary>
    public string EncryptionKey { get; set; } = "dev-only-exam-credential-key-change-me";

    public int KeyVersion { get; set; } = 1;
}

/// <summary>
/// Crypto for exam credentials. The password is a high-entropy CSPRNG secret, so the verifier is a fast keyed
/// HMAC (no slow hash needed, and no 10k-login CPU spike). An AES-GCM encrypted copy is kept only until the
/// exam window closes, so printed slips / resends don't require regenerating the password (docs/00 R-12).
/// Generating, verifying and revealing are all done here; the same instance is used at exam login (Phase 7).
/// </summary>
public interface IExamCredentialProtector
{
    string Generate();
    byte[] Hmac(string password);
    bool Verify(string password, byte[] expectedHmac);
    byte[] Encrypt(string password);
    string Decrypt(byte[] ciphertext);
    int KeyVersion { get; }
}

public sealed class ExamCredentialProtector(ExamCredentialOptions options) : IExamCredentialProtector
{
    // Unambiguous alphabet (no 0/O/1/I/l) — ~50 bits over 10 chars.
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private const int Length = 10;
    private const int NonceSize = 12;
    private const int TagSize = 16;

    private readonly byte[] _hmacKey = SHA256.HashData(Encoding.UTF8.GetBytes(options.Pepper));
    private readonly byte[] _encKey = SHA256.HashData(Encoding.UTF8.GetBytes(options.EncryptionKey));

    public int KeyVersion => options.KeyVersion;

    public string Generate()
    {
        var chars = new char[Length];
        for (var i = 0; i < Length; i++)
        {
            chars[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        }

        return new string(chars);
    }

    public byte[] Hmac(string password) => HMACSHA256.HashData(_hmacKey, Encoding.UTF8.GetBytes(password));

    public bool Verify(string password, byte[] expectedHmac)
        => CryptographicOperations.FixedTimeEquals(Hmac(password), expectedHmac);

    public byte[] Encrypt(string password)
    {
        var plain = Encoding.UTF8.GetBytes(password);
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var cipher = new byte[plain.Length];
        var tag = new byte[TagSize];
        using var aes = new AesGcm(_encKey, TagSize);
        aes.Encrypt(nonce, plain, cipher, tag);

        var output = new byte[NonceSize + TagSize + cipher.Length];
        Buffer.BlockCopy(nonce, 0, output, 0, NonceSize);
        Buffer.BlockCopy(tag, 0, output, NonceSize, TagSize);
        Buffer.BlockCopy(cipher, 0, output, NonceSize + TagSize, cipher.Length);
        return output;
    }

    public string Decrypt(byte[] ciphertext)
    {
        var nonce = ciphertext.AsSpan(0, NonceSize);
        var tag = ciphertext.AsSpan(NonceSize, TagSize);
        var cipher = ciphertext.AsSpan(NonceSize + TagSize);
        var plain = new byte[cipher.Length];
        using var aes = new AesGcm(_encKey, TagSize);
        aes.Decrypt(nonce, cipher, tag, plain);
        return Encoding.UTF8.GetString(plain);
    }
}
