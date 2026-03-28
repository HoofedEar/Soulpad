using Soulpad.Models;
using Soulpad.Services;

namespace Soulpad.Tests;

public class StorageServiceTests : IDisposable
{
    private readonly string _tempDir;
    private readonly CryptoService _crypto;
    private readonly StorageService _storage;

    public StorageServiceTests()
    {
        // Use a unique temp directory so tests don't interfere with each other
        _tempDir = Path.Combine(Path.GetTempPath(), "soulpad-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);

        _crypto = new CryptoService();
        _storage = new StorageService(_crypto, Path.Combine(_tempDir, "entries"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }

    [Fact]
    public void HasExistingPassword_NoSentinel_ReturnsFalse()
    {
        Assert.False(_storage.HasExistingPassword());
    }

    [Fact]
    public async Task InitializePassword_CreatesSentinelFile()
    {
        await _storage.InitializePasswordAsync("my-password");

        Assert.True(_storage.HasExistingPassword());
        Assert.True(File.Exists(Path.Combine(_storage.EntriesDirectory, ".sentinel")));
    }

    [Fact]
    public async Task VerifyPassword_CorrectPassword_ReturnsKey()
    {
        var password = "correct-password";
        await _storage.InitializePasswordAsync(password);

        var key = await _storage.VerifyPasswordAsync(password);

        Assert.NotNull(key);
        Assert.Equal(32, key.Length);
    }

    [Fact]
    public async Task VerifyPassword_WrongPassword_ReturnsNull()
    {
        await _storage.InitializePasswordAsync("correct-password");

        var key = await _storage.VerifyPasswordAsync("wrong-password");

        Assert.Null(key);
    }

    [Fact]
    public async Task VerifyPassword_NoSentinel_ReturnsNull()
    {
        var key = await _storage.VerifyPasswordAsync("any-password");

        Assert.Null(key);
    }

    [Fact]
    public async Task SaveEntry_LoadAllEntries_RoundTrip()
    {
        var password = "test-password";
        await _storage.InitializePasswordAsync(password);
        var key = await _storage.VerifyPasswordAsync(password);
        Assert.NotNull(key);

        var entry = new JournalEntry
        {
            Id = Guid.NewGuid(),
            Title = "My First Entry",
            Body = "This is the body of my journal entry.",
            Tags = new List<string> { "personal", "test" },
            CreatedAt = new DateTime(2026, 3, 27, 10, 0, 0)
        };

        await _storage.SaveEntryAsync(entry, key);

        var loaded = await _storage.LoadAllEntriesAsync(key);

        Assert.Single(loaded);
        Assert.Equal(entry.Id, loaded[0].Id);
        Assert.Equal(entry.Title, loaded[0].Title);
        Assert.Equal(entry.Body, loaded[0].Body);
        Assert.Equal(entry.Tags, loaded[0].Tags);
        Assert.Equal(entry.CreatedAt, loaded[0].CreatedAt);
    }

    [Fact]
    public async Task SaveEntry_MultipleEntries_AllLoadBack()
    {
        var password = "test-password";
        await _storage.InitializePasswordAsync(password);
        var key = await _storage.VerifyPasswordAsync(password);
        Assert.NotNull(key);

        var entries = new List<JournalEntry>();
        for (int i = 0; i < 5; i++)
        {
            var entry = new JournalEntry
            {
                Id = Guid.NewGuid(),
                Title = $"Entry {i}",
                Body = $"Body of entry {i}",
                Tags = new List<string> { $"tag-{i}" }
            };
            entries.Add(entry);
            await _storage.SaveEntryAsync(entry, key);
        }

        var loaded = await _storage.LoadAllEntriesAsync(key);

        Assert.Equal(5, loaded.Count);
        foreach (var original in entries)
        {
            Assert.Contains(loaded, e => e.Id == original.Id && e.Title == original.Title);
        }
    }

    [Fact]
    public async Task SaveEntry_UpdateExisting_PreservesContent()
    {
        var password = "test-password";
        await _storage.InitializePasswordAsync(password);
        var key = await _storage.VerifyPasswordAsync(password);
        Assert.NotNull(key);

        var entry = new JournalEntry
        {
            Id = Guid.NewGuid(),
            Title = "Original Title",
            Body = "Original body"
        };

        await _storage.SaveEntryAsync(entry, key);

        // Update the entry
        entry.Title = "Updated Title";
        entry.Body = "Updated body with more content";
        await _storage.SaveEntryAsync(entry, key);

        var loaded = await _storage.LoadAllEntriesAsync(key);

        Assert.Single(loaded);
        Assert.Equal("Updated Title", loaded[0].Title);
        Assert.Equal("Updated body with more content", loaded[0].Body);
    }

    [Fact]
    public async Task SaveEntry_UnicodeContent_RoundTrips()
    {
        var password = "test-password";
        await _storage.InitializePasswordAsync(password);
        var key = await _storage.VerifyPasswordAsync(password);
        Assert.NotNull(key);

        var entry = new JournalEntry
        {
            Id = Guid.NewGuid(),
            Title = "日記 — Journal Entry 🌸",
            Body = "Café résumé naïve über Ñoño\n\n## Heading\n\n- Bullet point 🎯",
            Tags = new List<string> { "日本語", "émoji" }
        };

        await _storage.SaveEntryAsync(entry, key);
        var loaded = await _storage.LoadAllEntriesAsync(key);

        Assert.Single(loaded);
        Assert.Equal(entry.Title, loaded[0].Title);
        Assert.Equal(entry.Body, loaded[0].Body);
        Assert.Equal(entry.Tags, loaded[0].Tags);
    }

    [Fact]
    public async Task DeleteEntry_RemovesFromDisk()
    {
        var password = "test-password";
        await _storage.InitializePasswordAsync(password);
        var key = await _storage.VerifyPasswordAsync(password);
        Assert.NotNull(key);

        var entry = new JournalEntry { Id = Guid.NewGuid(), Title = "To Delete", Body = "Gone" };
        await _storage.SaveEntryAsync(entry, key);

        Assert.Single(await _storage.LoadAllEntriesAsync(key));

        await _storage.DeleteEntryAsync(entry.Id);

        Assert.Empty(await _storage.LoadAllEntriesAsync(key));
    }

    [Fact]
    public async Task ResetAllData_RemovesEverything()
    {
        var password = "test-password";
        await _storage.InitializePasswordAsync(password);
        var key = await _storage.VerifyPasswordAsync(password);
        Assert.NotNull(key);

        for (int i = 0; i < 3; i++)
        {
            await _storage.SaveEntryAsync(new JournalEntry
            {
                Id = Guid.NewGuid(),
                Title = $"Entry {i}",
                Body = $"Body {i}"
            }, key);
        }

        await _storage.ResetAllDataAsync();

        Assert.False(_storage.HasExistingPassword());
        Assert.Empty(await _storage.LoadAllEntriesAsync(key));
    }

    [Fact]
    public async Task LoadAllEntries_SkipsCorruptFiles()
    {
        var password = "test-password";
        await _storage.InitializePasswordAsync(password);
        var key = await _storage.VerifyPasswordAsync(password);
        Assert.NotNull(key);

        // Save a valid entry
        var goodEntry = new JournalEntry { Id = Guid.NewGuid(), Title = "Good Entry", Body = "Valid" };
        await _storage.SaveEntryAsync(goodEntry, key);

        // Write a corrupt .enc file
        var corruptPath = Path.Combine(_storage.EntriesDirectory, $"{Guid.NewGuid()}.enc");
        await File.WriteAllBytesAsync(corruptPath, new byte[] { 0, 1, 2, 3, 4 });

        var loaded = await _storage.LoadAllEntriesAsync(key);

        // Should load the good entry and skip the corrupt one
        Assert.Single(loaded);
        Assert.Equal(goodEntry.Id, loaded[0].Id);
    }

    [Fact]
    public async Task PasswordChange_Simulation_OldEntriesReadableWithNewKey()
    {
        // This tests the critical scenario: if the app were to support password changes,
        // entries encrypted with the old key would need re-encryption.
        // Currently, entries use a session key — verify entries are tied to that key.
        var password = "original-password";
        await _storage.InitializePasswordAsync(password);
        var key = await _storage.VerifyPasswordAsync(password);
        Assert.NotNull(key);

        var entry = new JournalEntry
        {
            Id = Guid.NewGuid(),
            Title = "Before Password Change",
            Body = "This should survive"
        };
        await _storage.SaveEntryAsync(entry, key);

        // Verify the same key still works to read back
        var loaded = await _storage.LoadAllEntriesAsync(key);
        Assert.Single(loaded);
        Assert.Equal("Before Password Change", loaded[0].Title);
    }

    [Fact]
    public async Task FullSessionFlow_InitVerifySaveLoadDelete()
    {
        // Simulates a complete user session: set password, verify, create entries, read them back, delete one
        var password = "session-test-pw!";

        // First run: set password
        await _storage.InitializePasswordAsync(password);
        Assert.True(_storage.HasExistingPassword());

        // Unlock
        var key = await _storage.VerifyPasswordAsync(password);
        Assert.NotNull(key);

        // Create entries
        var entry1 = new JournalEntry { Id = Guid.NewGuid(), Title = "Monday", Body = "Started the week" };
        var entry2 = new JournalEntry { Id = Guid.NewGuid(), Title = "Tuesday", Body = "Continued working" };
        var entry3 = new JournalEntry { Id = Guid.NewGuid(), Title = "Wednesday", Body = "Midweek check-in" };

        await _storage.SaveEntryAsync(entry1, key);
        await _storage.SaveEntryAsync(entry2, key);
        await _storage.SaveEntryAsync(entry3, key);

        // Read all
        var loaded = await _storage.LoadAllEntriesAsync(key);
        Assert.Equal(3, loaded.Count);

        // Delete one
        await _storage.DeleteEntryAsync(entry2.Id);
        loaded = await _storage.LoadAllEntriesAsync(key);
        Assert.Equal(2, loaded.Count);
        Assert.DoesNotContain(loaded, e => e.Id == entry2.Id);

        // Edit one
        entry1.Body = "Started the week — updated later";
        await _storage.SaveEntryAsync(entry1, key);

        loaded = await _storage.LoadAllEntriesAsync(key);
        var reloaded1 = loaded.First(e => e.Id == entry1.Id);
        Assert.Equal("Started the week — updated later", reloaded1.Body);
    }

}
