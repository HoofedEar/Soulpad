using System;
using System.Security.Cryptography;
using System.Text;

namespace Soulpad.Services;

public class CryptoService : ICryptoService
{
    // "SOUL" magic bytes
    private static readonly byte[] Magic = "SOUL"u8.ToArray();
    private const byte FormatVersion = 1;
    private const int SaltSize = 16;
    private const int NonceSize = 12; // AES-GCM standard
    private const int TagSize = 16;   // AES-GCM standard
    private const int KeySize = 32;   // AES-256
    private const int Iterations = 600_000;
    private const int HeaderSize = 4 + 1 + SaltSize + NonceSize + TagSize; // magic + version + salt + nonce + tag

    public byte[] DeriveKey(string password, byte[] salt)
    {
        return Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(password),
            salt,
            Iterations,
            HashAlgorithmName.SHA256,
            KeySize);
    }

    public byte[] Encrypt(byte[] plaintext, string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var key = DeriveKey(password, salt);
        return EncryptWithKey(plaintext, key, salt);
    }

    public byte[] EncryptWithKey(byte[] plaintext, byte[] key, byte[] salt)
    {
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var ciphertext = new byte[plaintext.Length];
        var tag = new byte[TagSize];

        using var aes = new AesGcm(key, TagSize);
        aes.Encrypt(nonce, plaintext, ciphertext, tag);

        // Build payload: magic + version + salt + nonce + tag + ciphertext
        var payload = new byte[HeaderSize + ciphertext.Length];
        var offset = 0;

        Buffer.BlockCopy(Magic, 0, payload, offset, Magic.Length);
        offset += Magic.Length;

        payload[offset] = FormatVersion;
        offset += 1;

        Buffer.BlockCopy(salt, 0, payload, offset, SaltSize);
        offset += SaltSize;

        Buffer.BlockCopy(nonce, 0, payload, offset, NonceSize);
        offset += NonceSize;

        Buffer.BlockCopy(tag, 0, payload, offset, TagSize);
        offset += TagSize;

        Buffer.BlockCopy(ciphertext, 0, payload, offset, ciphertext.Length);

        return payload;
    }

    public byte[] Decrypt(byte[] payload, string password)
    {
        ValidatePayload(payload);

        var salt = new byte[SaltSize];
        Buffer.BlockCopy(payload, 5, salt, 0, SaltSize);

        var key = DeriveKey(password, salt);
        return DecryptWithKey(payload, key);
    }

    public byte[] DecryptWithKey(byte[] payload, byte[] key)
    {
        ValidatePayload(payload);

        var offset = 5; // skip magic + version

        var salt = new byte[SaltSize];
        Buffer.BlockCopy(payload, offset, salt, 0, SaltSize);
        offset += SaltSize;

        var nonce = new byte[NonceSize];
        Buffer.BlockCopy(payload, offset, nonce, 0, NonceSize);
        offset += NonceSize;

        var tag = new byte[TagSize];
        Buffer.BlockCopy(payload, offset, tag, 0, TagSize);
        offset += TagSize;

        var ciphertextLength = payload.Length - HeaderSize;
        var ciphertext = new byte[ciphertextLength];
        Buffer.BlockCopy(payload, offset, ciphertext, 0, ciphertextLength);

        var plaintext = new byte[ciphertextLength];

        using var aes = new AesGcm(key, TagSize);
        aes.Decrypt(nonce, ciphertext, tag, plaintext);

        return plaintext;
    }

    private static void ValidatePayload(byte[] payload)
    {
        if (payload.Length < HeaderSize)
            throw new ArgumentException("Payload is too short to be a valid encrypted file.");

        if (payload[0] != Magic[0] || payload[1] != Magic[1] ||
            payload[2] != Magic[2] || payload[3] != Magic[3])
            throw new ArgumentException("Invalid file format: missing SOUL magic bytes.");

        if (payload[4] != FormatVersion)
            throw new ArgumentException($"Unsupported format version: {payload[4]}");
    }
}
