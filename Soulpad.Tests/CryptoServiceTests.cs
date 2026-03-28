using System.Security.Cryptography;
using System.Text;
using Soulpad.Services;

namespace Soulpad.Tests;

public class CryptoServiceTests
{
    private readonly CryptoService _crypto = new();

    [Fact]
    public void Encrypt_Decrypt_RoundTrip_ReturnsOriginalPlaintext()
    {
        var plaintext = Encoding.UTF8.GetBytes("Hello, Soulpad!");
        var password = "test-password-123";

        var payload = _crypto.Encrypt(plaintext, password);
        var decrypted = _crypto.Decrypt(payload, password);

        Assert.Equal(plaintext, decrypted);
    }

    [Fact]
    public void Encrypt_Decrypt_EmptyPlaintext_RoundTrips()
    {
        var plaintext = Array.Empty<byte>();
        var password = "test-password-123";

        var payload = _crypto.Encrypt(plaintext, password);
        var decrypted = _crypto.Decrypt(payload, password);

        Assert.Equal(plaintext, decrypted);
    }

    [Fact]
    public void Encrypt_Decrypt_LargePlaintext_RoundTrips()
    {
        var plaintext = new byte[100_000];
        Random.Shared.NextBytes(plaintext);
        var password = "test-password-123";

        var payload = _crypto.Encrypt(plaintext, password);
        var decrypted = _crypto.Decrypt(payload, password);

        Assert.Equal(plaintext, decrypted);
    }

    [Fact]
    public void Encrypt_Decrypt_UnicodeContent_RoundTrips()
    {
        var text = "日記エントリー 🌸 café résumé — em dash";
        var plaintext = Encoding.UTF8.GetBytes(text);
        var password = "пароль-密码-パスワード";

        var payload = _crypto.Encrypt(plaintext, password);
        var decrypted = _crypto.Decrypt(payload, password);

        Assert.Equal(text, Encoding.UTF8.GetString(decrypted));
    }

    [Fact]
    public void Decrypt_WithWrongPassword_ThrowsCryptographicException()
    {
        var plaintext = Encoding.UTF8.GetBytes("secret");
        var payload = _crypto.Encrypt(plaintext, "correct-password");

        Assert.ThrowsAny<CryptographicException>(() =>
            _crypto.Decrypt(payload, "wrong-password"));
    }

    [Fact]
    public void Encrypt_ProducesDifferentPayloadsEachTime()
    {
        var plaintext = Encoding.UTF8.GetBytes("same input");
        var password = "same-password";

        var payload1 = _crypto.Encrypt(plaintext, password);
        var payload2 = _crypto.Encrypt(plaintext, password);

        // Different salt and nonce each time
        Assert.NotEqual(payload1, payload2);

        // But both decrypt to the same plaintext
        Assert.Equal(plaintext, _crypto.Decrypt(payload1, password));
        Assert.Equal(plaintext, _crypto.Decrypt(payload2, password));
    }

    [Fact]
    public void Payload_HasCorrectMagicBytesAndVersion()
    {
        var payload = _crypto.Encrypt("test"u8.ToArray(), "password");

        Assert.Equal((byte)'S', payload[0]);
        Assert.Equal((byte)'O', payload[1]);
        Assert.Equal((byte)'U', payload[2]);
        Assert.Equal((byte)'L', payload[3]);
        Assert.Equal(1, payload[4]); // format version
    }

    [Fact]
    public void Payload_HasCorrectLength()
    {
        var plaintext = Encoding.UTF8.GetBytes("test data");
        var payload = _crypto.Encrypt(plaintext, "password");

        // Header: magic(4) + version(1) + salt(16) + nonce(12) + tag(16) = 49
        var expectedLength = 49 + plaintext.Length;
        Assert.Equal(expectedLength, payload.Length);
    }

    [Fact]
    public void Decrypt_TamperedCiphertext_ThrowsCryptographicException()
    {
        var payload = _crypto.Encrypt("secret"u8.ToArray(), "password");

        // Flip a byte in the ciphertext region (after the 49-byte header)
        payload[^1] ^= 0xFF;

        Assert.ThrowsAny<CryptographicException>(() =>
            _crypto.Decrypt(payload, "password"));
    }

    [Fact]
    public void Decrypt_TamperedTag_ThrowsCryptographicException()
    {
        var payload = _crypto.Encrypt("secret"u8.ToArray(), "password");

        // Flip a byte in the tag region (offset 33-48)
        payload[33] ^= 0xFF;

        Assert.ThrowsAny<CryptographicException>(() =>
            _crypto.Decrypt(payload, "password"));
    }

    [Fact]
    public void Decrypt_TruncatedPayload_ThrowsArgumentException()
    {
        var payload = _crypto.Encrypt("secret"u8.ToArray(), "password");
        var truncated = payload[..10];

        Assert.Throws<ArgumentException>(() =>
            _crypto.Decrypt(truncated, "password"));
    }

    [Fact]
    public void Decrypt_BadMagicBytes_ThrowsArgumentException()
    {
        var payload = _crypto.Encrypt("secret"u8.ToArray(), "password");
        payload[0] = (byte)'X';

        Assert.Throws<ArgumentException>(() =>
            _crypto.Decrypt(payload, "password"));
    }

    [Fact]
    public void Decrypt_BadFormatVersion_ThrowsArgumentException()
    {
        var payload = _crypto.Encrypt("secret"u8.ToArray(), "password");
        payload[4] = 99;

        Assert.Throws<ArgumentException>(() =>
            _crypto.Decrypt(payload, "password"));
    }

    [Fact]
    public void EncryptWithKey_DecryptWithKey_RoundTrip()
    {
        var password = "test-password";
        var salt = RandomNumberGenerator.GetBytes(16);
        var key = _crypto.DeriveKey(password, salt);
        var plaintext = Encoding.UTF8.GetBytes("entry content");

        var payload = _crypto.EncryptWithKey(plaintext, key, salt);
        var decrypted = _crypto.DecryptWithKey(payload, key);

        Assert.Equal(plaintext, decrypted);
    }

    [Fact]
    public void DeriveKey_SameInputs_ProducesSameKey()
    {
        var password = "deterministic";
        var salt = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16 };

        var key1 = _crypto.DeriveKey(password, salt);
        var key2 = _crypto.DeriveKey(password, salt);

        Assert.Equal(key1, key2);
    }

    [Fact]
    public void DeriveKey_DifferentPasswords_ProduceDifferentKeys()
    {
        var salt = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16 };

        var key1 = _crypto.DeriveKey("password-one", salt);
        var key2 = _crypto.DeriveKey("password-two", salt);

        Assert.NotEqual(key1, key2);
    }

    [Fact]
    public void DeriveKey_Returns256BitKey()
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var key = _crypto.DeriveKey("password", salt);

        Assert.Equal(32, key.Length); // 256 bits
    }

    [Fact]
    public void Encrypt_ThenDecryptWithDerivedKey_Works()
    {
        // Simulates the app flow: Encrypt with password, then use derived key for subsequent operations
        var password = "session-password";
        var plaintext = Encoding.UTF8.GetBytes("first entry");

        var payload = _crypto.Encrypt(plaintext, password);

        // Extract salt from payload and derive key (like VerifyPasswordAsync does)
        var salt = new byte[16];
        Buffer.BlockCopy(payload, 5, salt, 0, 16);
        var key = _crypto.DeriveKey(password, salt);

        // Decrypt with the derived key
        var decrypted = _crypto.DecryptWithKey(payload, key);
        Assert.Equal(plaintext, decrypted);

        // Encrypt a new entry with the same key but different salt
        var newSalt = RandomNumberGenerator.GetBytes(16);
        var newPlaintext = Encoding.UTF8.GetBytes("second entry");
        var newPayload = _crypto.EncryptWithKey(newPlaintext, key, newSalt);

        // The session key can't decrypt this because the key was derived from a different salt
        // We need a key derived from the new salt — but that's NOT how the app works.
        // The app reuses the SAME key for all entries. Let's verify that works:
        var decrypted2 = _crypto.DecryptWithKey(newPayload, key);
        Assert.Equal(newPlaintext, decrypted2);
    }
}
