using System;
using System.IO;
using System.Threading.Tasks;

namespace Soulpad.Services;

public class StorageMigrationService
{
    private readonly IStorageLocationService _location;

    public StorageMigrationService(IStorageLocationService location)
    {
        _location = location;
    }

    /// <summary>
    /// Checks whether the target folder already contains Soulpad data.
    /// </summary>
    public bool TargetHasExistingData(string targetPath)
    {
        var sentinelPath = Path.Combine(targetPath, "entries", ".sentinel");
        return File.Exists(sentinelPath);
    }

    /// <summary>
    /// Validates that the target folder is writable.
    /// </summary>
    public bool IsTargetWritable(string targetPath)
    {
        try
        {
            Directory.CreateDirectory(targetPath);
            var testFile = Path.Combine(targetPath, ".soulpad-write-test");
            File.WriteAllText(testFile, "test");
            File.Delete(testFile);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Moves current entries and settings to the target folder.
    /// Uses copy-then-delete for safety and cross-drive support.
    /// </summary>
    public async Task MoveDataToAsync(string targetPath)
    {
        var sourceEntriesDir = _location.EntriesDirectory;
        var sourceSettingsFile = _location.SettingsFilePath;
        var targetEntriesDir = Path.Combine(targetPath, "entries");

        Directory.CreateDirectory(targetEntriesDir);

        // Copy all entry files
        if (Directory.Exists(sourceEntriesDir))
        {
            foreach (var file in Directory.GetFiles(sourceEntriesDir))
            {
                var destFile = Path.Combine(targetEntriesDir, Path.GetFileName(file));
                await CopyFileAsync(file, destFile);
            }
        }

        // Copy settings.json
        if (File.Exists(sourceSettingsFile))
        {
            var targetSettingsFile = Path.Combine(targetPath, "settings.json");
            await CopyFileAsync(sourceSettingsFile, targetSettingsFile);
        }

        // Verify all files were copied before deleting originals
        if (Directory.Exists(sourceEntriesDir))
        {
            foreach (var file in Directory.GetFiles(sourceEntriesDir))
            {
                var destFile = Path.Combine(targetEntriesDir, Path.GetFileName(file));
                if (!File.Exists(destFile))
                    throw new IOException($"Verification failed: {destFile} was not copied.");
            }
        }

        // Update the pointer
        _location.SetCustomLocation(targetPath);

        // Delete originals only after pointer is updated
        if (Directory.Exists(sourceEntriesDir))
        {
            foreach (var file in Directory.GetFiles(sourceEntriesDir))
                File.Delete(file);
        }

        if (File.Exists(sourceSettingsFile))
            File.Delete(sourceSettingsFile);
    }

    /// <summary>
    /// Replaces the target folder's entries with the current data.
    /// </summary>
    public async Task ReplaceTargetDataAsync(string targetPath)
    {
        var targetEntriesDir = Path.Combine(targetPath, "entries");

        // Clear existing entries at target
        if (Directory.Exists(targetEntriesDir))
        {
            foreach (var file in Directory.GetFiles(targetEntriesDir))
                File.Delete(file);
        }

        // Clear existing settings at target
        var targetSettingsFile = Path.Combine(targetPath, "settings.json");
        if (File.Exists(targetSettingsFile))
            File.Delete(targetSettingsFile);

        // Now move our data there
        await MoveDataToAsync(targetPath);
    }

    /// <summary>
    /// Adopts the target folder's existing data without moving anything.
    /// The current data is left in place at the old location.
    /// </summary>
    public void AdoptExistingData(string targetPath)
    {
        _location.SetCustomLocation(targetPath);
    }

    /// <summary>
    /// Checks whether the target path is the same as the current data directory.
    /// </summary>
    public bool IsSameAsCurrentLocation(string targetPath)
    {
        return string.Equals(
            Path.GetFullPath(targetPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
            Path.GetFullPath(_location.DataDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
            StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Checks whether the target is the app's default directory.
    /// </summary>
    public bool IsDefaultLocation(string targetPath)
    {
        return string.Equals(
            Path.GetFullPath(targetPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
            Path.GetFullPath(AppContext.BaseDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
            StringComparison.OrdinalIgnoreCase);
    }

    private static async Task CopyFileAsync(string source, string destination)
    {
        const int bufferSize = 81920;
        await using var sourceStream = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize, true);
        await using var destStream = new FileStream(destination, FileMode.Create, FileAccess.Write, FileShare.None, bufferSize, true);
        await sourceStream.CopyToAsync(destStream);
    }
}
