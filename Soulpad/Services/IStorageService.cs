using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Soulpad.Models;

namespace Soulpad.Services;

public interface IStorageService
{
    /// <summary>
    /// Path to the entries directory.
    /// </summary>
    string EntriesDirectory { get; }

    /// <summary>
    /// Returns true if a sentinel file exists (i.e., a password has been set).
    /// </summary>
    bool HasExistingPassword();

    /// <summary>
    /// Creates the sentinel file with the given password. Called on first run.
    /// </summary>
    Task InitializePasswordAsync(string password);

    /// <summary>
    /// Attempts to decrypt the sentinel file with the given password.
    /// Returns the derived key if successful, null if password is wrong.
    /// </summary>
    Task<byte[]?> VerifyPasswordAsync(string password);

    /// <summary>
    /// Loads all entries using the session key.
    /// </summary>
    Task<List<JournalEntry>> LoadAllEntriesAsync(byte[] key);

    /// <summary>
    /// Saves an entry using the session key.
    /// </summary>
    Task SaveEntryAsync(JournalEntry entry, byte[] key);

    /// <summary>
    /// Deletes an entry file.
    /// </summary>
    Task DeleteEntryAsync(Guid id);

    /// <summary>
    /// Deletes all entries and the sentinel file, fully resetting the app.
    /// </summary>
    Task ResetAllDataAsync();
}
