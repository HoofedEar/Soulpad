using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Soulpad.Models;

namespace Soulpad.Services;

public class StorageService : IStorageService
{
    private readonly ICryptoService _crypto;
    private readonly string _entriesDirectory;
    private static readonly string SentinelContent = """{"sentinel":"SOULPAD_PASSWORD_VALID"}""";

    public StorageService(ICryptoService crypto, IStorageLocationService storageLocation)
        : this(crypto, storageLocation.EntriesDirectory)
    {
    }

    public StorageService(ICryptoService crypto, string entriesDirectory)
    {
        _crypto = crypto;
        _entriesDirectory = entriesDirectory;
        Directory.CreateDirectory(_entriesDirectory);
    }

    public string EntriesDirectory => _entriesDirectory;

    private string SentinelPath => Path.Combine(EntriesDirectory, ".sentinel");

    public bool HasExistingPassword() => File.Exists(SentinelPath);

    public async Task InitializePasswordAsync(string password)
    {
        var plaintext = Encoding.UTF8.GetBytes(SentinelContent);
        var payload = _crypto.Encrypt(plaintext, password);
        await File.WriteAllBytesAsync(SentinelPath, payload);
    }

    public async Task<byte[]?> VerifyPasswordAsync(string password)
    {
        if (!File.Exists(SentinelPath))
            return null;

        var payload = await File.ReadAllBytesAsync(SentinelPath);

        try
        {
            // Extract salt from payload to derive the key
            var salt = new byte[16];
            Buffer.BlockCopy(payload, 5, salt, 0, 16); // offset 5 = after magic(4) + version(1)

            var key = _crypto.DeriveKey(password, salt);
            var plaintext = _crypto.DecryptWithKey(payload, key);
            var text = Encoding.UTF8.GetString(plaintext);

            if (text == SentinelContent)
                return key;

            return null;
        }
        catch (CryptographicException)
        {
            // Wrong password — AES-GCM tag mismatch
            return null;
        }
    }

    public async Task<List<JournalEntry>> LoadAllEntriesAsync(byte[] key)
    {
        var entries = new List<JournalEntry>();
        var dir = new DirectoryInfo(EntriesDirectory);

        foreach (var file in dir.GetFiles("*.enc"))
        {
            try
            {
                var payload = await File.ReadAllBytesAsync(file.FullName);
                var plaintext = _crypto.DecryptWithKey(payload, key);
                var json = Encoding.UTF8.GetString(plaintext);
                var entry = JsonSerializer.Deserialize<JournalEntry>(json);
                if (entry != null)
                    entries.Add(entry);
            }
            catch (Exception)
            {
                // Skip corrupt entries
            }
        }

        return entries;
    }

    public async Task SaveEntryAsync(JournalEntry entry, byte[] key)
    {
        entry.ModifiedAt = DateTime.Now;
        var json = JsonSerializer.Serialize(entry);
        var plaintext = Encoding.UTF8.GetBytes(json);

        // Read existing file to get the salt, or generate a new one
        var filePath = Path.Combine(EntriesDirectory, $"{entry.Id}.enc");
        byte[] salt;

        if (File.Exists(filePath))
        {
            var existing = await File.ReadAllBytesAsync(filePath);
            salt = new byte[16];
            Buffer.BlockCopy(existing, 5, salt, 0, 16);
        }
        else
        {
            salt = RandomNumberGenerator.GetBytes(16);
        }

        var payload = _crypto.EncryptWithKey(plaintext, key, salt);
        await File.WriteAllBytesAsync(filePath, payload);
    }

    public Task DeleteEntryAsync(Guid id)
    {
        var filePath = Path.Combine(EntriesDirectory, $"{id}.enc");
        if (File.Exists(filePath))
            File.Delete(filePath);
        return Task.CompletedTask;
    }

    private static readonly byte[] SoulMagic = "SOUL"u8.ToArray();
    private const byte FormatVersion = 1;

    public Task ResetAllDataAsync()
    {
        var dir = new DirectoryInfo(EntriesDirectory);

        foreach (var file in dir.GetFiles("*.enc"))
        {
            var name = Path.GetFileNameWithoutExtension(file.Name);
            if (Guid.TryParse(name, out _) && HasSoulHeader(file.FullName))
                file.Delete();
        }

        if (File.Exists(SentinelPath))
            File.Delete(SentinelPath);

        return Task.CompletedTask;
    }

    private static bool HasSoulHeader(string path)
    {
        using var stream = File.OpenRead(path);
        Span<byte> header = stackalloc byte[5];
        if (stream.Read(header) < 5)
            return false;

        return header[0] == SoulMagic[0]
            && header[1] == SoulMagic[1]
            && header[2] == SoulMagic[2]
            && header[3] == SoulMagic[3]
            && header[4] == FormatVersion;
    }
}
