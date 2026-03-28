namespace Soulpad.Services;

public interface ICryptoService
{
    /// <summary>
    /// Derives a 256-bit key from a password and salt using PBKDF2.
    /// </summary>
    byte[] DeriveKey(string password, byte[] salt);

    /// <summary>
    /// Encrypts plaintext using AES-256-GCM. Returns a payload containing salt, nonce, tag, and ciphertext.
    /// </summary>
    byte[] Encrypt(byte[] plaintext, string password);

    /// <summary>
    /// Decrypts a payload produced by Encrypt. Throws if password is wrong (tag mismatch).
    /// </summary>
    byte[] Decrypt(byte[] payload, string password);

    /// <summary>
    /// Encrypts plaintext using an already-derived key and a provided salt.
    /// </summary>
    byte[] EncryptWithKey(byte[] plaintext, byte[] key, byte[] salt);

    /// <summary>
    /// Decrypts a payload using an already-derived key. The salt in the payload is ignored for derivation.
    /// </summary>
    byte[] DecryptWithKey(byte[] payload, byte[] key);
}
