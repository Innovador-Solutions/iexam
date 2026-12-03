using System.Security.Cryptography;
using System.Text;

namespace iExam.Infrastructure.Security;

/// <summary>
/// Protects personally identifiable fields (e.g. CNIC/B-Form). <see cref="Hash"/> is a keyed HMAC used for a
/// unique, non-reversible lookup column (duplicate detection without storing the value); <see cref="Encrypt"/>
/// / <see cref="Decrypt"/> use AES-GCM for the recoverable value. Keys come from configuration/Key Vault.
/// </summary>
public interface IPiiProtector
{
    byte[] Hash(string value);
    byte[] Encrypt(string plaintext);
    string Decrypt(byte[] ciphertext);
}

public sealed class PiiProtectorOptions
{
    public const string SectionName = "Pii";
    public string HashPepper { get; set; } = "dev-only-pii-hash-pepper-change-me";
    public string EncryptionKey { get; set; } = "dev-only-pii-encryption-key-change-me";
}

/// <summary>AES-GCM (256-bit) + HMAC-SHA256. Ciphertext layout: [12-byte nonce][16-byte tag][ciphertext].</summary>
public sealed class PiiProtector(PiiProtectorOptions options) : IPiiProtector
{
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private readonly byte[] _hmacKey = SHA256.HashData(Encoding.UTF8.GetBytes(options.HashPepper));
    private readonly byte[] _encKey = SHA256.HashData(Encoding.UTF8.GetBytes(options.EncryptionKey));

    public byte[] Hash(string value) => HMACSHA256.HashData(_hmacKey, Encoding.UTF8.GetBytes(value.Trim()));

    public byte[] Encrypt(string plaintext)
    {
        var plain = Encoding.UTF8.GetBytes(plaintext);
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
