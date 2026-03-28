using System;
using System.IO;
using System.Text.Json;
using Soulpad.Models;

namespace Soulpad.Services;

public class SettingsService : ISettingsService
{
    private readonly string _settingsPath;

    public AppSettings Settings { get; private set; }

    public event Action? SettingsChanged;

    public SettingsService(IStorageLocationService storageLocation)
    {
        _settingsPath = storageLocation.SettingsFilePath;
        Settings = Load();
    }

    private AppSettings Load()
    {
        try
        {
            if (File.Exists(_settingsPath))
            {
                var json = File.ReadAllText(_settingsPath);
                return JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
            }
        }
        catch
        {
            // Fall back to defaults on any error
        }

        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            var json = JsonSerializer.Serialize(Settings, new JsonSerializerOptions
            {
                WriteIndented = true
            });
            File.WriteAllText(_settingsPath, json);
            SettingsChanged?.Invoke();
        }
        catch
        {
            // Silently fail — settings are non-critical
        }
    }
}
