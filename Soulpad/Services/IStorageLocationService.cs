namespace Soulpad.Services;

public interface IStorageLocationService
{
    /// <summary>
    /// The root data directory (custom or default AppContext.BaseDirectory).
    /// </summary>
    string DataDirectory { get; }

    /// <summary>
    /// Path to the entries subdirectory.
    /// </summary>
    string EntriesDirectory { get; }

    /// <summary>
    /// Path to settings.json within the data directory.
    /// </summary>
    string SettingsFilePath { get; }

    /// <summary>
    /// True if a custom location has been configured via .entry-loc.
    /// </summary>
    bool IsCustomLocation { get; }

    /// <summary>
    /// Checks whether the configured data directory exists and is accessible.
    /// </summary>
    bool IsDataDirectoryAccessible();

    /// <summary>
    /// Writes the custom path to .entry-loc.
    /// </summary>
    void SetCustomLocation(string path);

    /// <summary>
    /// Removes .entry-loc, reverting to the default location.
    /// </summary>
    void ClearCustomLocation();
}
