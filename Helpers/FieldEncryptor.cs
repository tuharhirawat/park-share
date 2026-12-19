using System.Security.Cryptography;
using System.Text;

namespace ParkMitra_BE.Helpers;

// Encrypts bank account numbers and PANs before they are saved. Stored as: nonce + tag + encrypted bytes.
public class FieldEncryptor
{
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private readonly byte[] _key;

    public FieldEncryptor(IConfiguration configuration)
    {
        var base64Key = configuration["Security:PayoutKey"];
        if (string.IsNullOrWhiteSpace(base64Key))
            throw new InvalidOperationException("Security:PayoutKey is not configured.");

        _key = Convert.FromBase64String(base64Key);
        if (_key.Length != 32)
            throw new InvalidOperationException("Security:PayoutKey must be 32 bytes, base64 encoded.");
    }

    public string Encrypt(string plainText)
    {
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var plain = Encoding.UTF8.GetBytes(plainText);
        var encrypted = new byte[plain.Length];
        var tag = new byte[TagSize];

        using var aes = new AesGcm(_key, TagSize);
        aes.Encrypt(nonce, plain, encrypted, tag);

        return Convert.ToBase64String(nonce.Concat(tag).Concat(encrypted).ToArray());
    }

    public string Decrypt(string stored)
    {
        var all = Convert.FromBase64String(stored);
        var nonce = all[..NonceSize];
        var tag = all[NonceSize..(NonceSize + TagSize)];
        var encrypted = all[(NonceSize + TagSize)..];
        var plain = new byte[encrypted.Length];

        using var aes = new AesGcm(_key, TagSize);
        aes.Decrypt(nonce, encrypted, tag, plain);

        return Encoding.UTF8.GetString(plain);
    }
}