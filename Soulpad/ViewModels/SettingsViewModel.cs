using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Soulpad.Models;
using Soulpad.Services;

namespace Soulpad.ViewModels;

public partial class SettingsViewModel : ViewModelBase
{
    private readonly ISettingsService _settingsService;
    private readonly IStorageLocationService _storageLocation;
    private readonly StorageMigrationService _migration;

    [ObservableProperty]
    private bool _isVisible;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEditorTab))]
    [NotifyPropertyChangedFor(nameof(IsSecurityTab))]
    [NotifyPropertyChangedFor(nameof(IsStorageTab))]
    [NotifyPropertyChangedFor(nameof(IsKeymapTab))]
    [NotifyPropertyChangedFor(nameof(IsAboutTab))]
    private string _selectedTab = "Editor";

    public bool IsEditorTab => SelectedTab == "Editor";
    public bool IsSecurityTab => SelectedTab == "Security";
    public bool IsStorageTab => SelectedTab == "Storage";
    public bool IsKeymapTab => SelectedTab == "Keymap";
    public bool IsAboutTab => SelectedTab == "About";

    [ObservableProperty]
    private string _currentStoragePath = string.Empty;

    [ObservableProperty]
    private bool _isStorageBusy;

    [ObservableProperty]
    private string _selectedTheme;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PreviewFontFamily))]
    private string _selectedFont;

    [ObservableProperty]
    private int _selectedFontSize;

    [ObservableProperty]
    private LockTimeoutOption _selectedLockTimeout;

    [ObservableProperty]
    private bool _privacyOverlayEnabled;

    [ObservableProperty]
    private AutoSaveOption _selectedAutoSaveDelay;

    [ObservableProperty]
    private bool _readableLineLength;

    [ObservableProperty]
    private string _selectedDateTimeFormat;

    public FontFamily PreviewFontFamily => new FontFamily(SelectedFont);

    public ObservableCollection<string> Tabs { get; } = new() { "Editor", "Security", "Storage", "Keymap", "About" };

    public ObservableCollection<LockTimeoutOption> LockTimeoutOptions { get; } = new()
    {
        new(0, "Disabled"),
        new(10, "10 seconds"),
        new(30, "30 seconds"),
        new(60, "1 minute"),
        new(120, "2 minutes"),
        new(300, "5 minutes"),
        new(600, "10 minutes"),
        new(900, "15 minutes"),
        new(1800, "30 minutes"),
    };

    public ObservableCollection<AutoSaveOption> AutoSaveOptions { get; } = new()
    {
        new(0, "Disabled"),
        new(1000, "1 second"),
        new(3000, "3 seconds"),
        new(5000, "5 seconds"),
        new(10000, "10 seconds"),
        new(30000, "30 seconds"),
    };

    public ObservableCollection<string> DateTimeFormatOptions { get; } = new() { "12h", "24h" };

    public event Action? InactivityTimeoutChanged;

    /// <summary>
    /// Raised when the ViewModel needs the View to open a folder picker.
    /// The View subscribes and provides the selected path (or null if cancelled).
    /// </summary>
    public event Func<Task<string?>>? FolderPickerRequested;

    /// <summary>
    /// Raised when the ViewModel needs to show a conflict resolution dialog.
    /// Parameters: title, message, buttons, callback.
    /// </summary>
    public event Action<string, string, List<DialogButton>, Action<string>>? DialogRequested;

    /// <summary>
    /// Raised after storage migration completes to trigger an app restart.
    /// </summary>
    public event Action? RestartRequested;

    public string AppVersion
    {
        get
        {
            var version = Assembly.GetExecutingAssembly()
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                ?? Assembly.GetExecutingAssembly().GetName().Version?.ToString()
                ?? "1.0.0";

            var plusIndex = version.IndexOf('+');
            if (plusIndex >= 0 && version.Length > plusIndex + 7)
                version = version[..(plusIndex + 8)]; // keep "+" plus 7-char short hash

            return version;
        }
    }

    public ObservableCollection<string> ThemeOptions { get; } = new() { "Light", "Dark", "System" };

    public ObservableCollection<string> FontOptions { get; } = LoadSystemFonts();

    public ObservableCollection<int> FontSizeOptions { get; } = new() { 11, 12, 13, 14, 15, 16, 18, 20, 22, 24, 26, 28, 30, 32, 34, 36 };

    private static ObservableCollection<string> LoadSystemFonts()
    {
        var fonts = new ObservableCollection<string>();
        foreach (var font in FontManager.Current.SystemFonts.OrderBy(f => f.Name))
        {
            fonts.Add(font.Name);
        }
        return fonts;
    }

    public SettingsViewModel(ISettingsService settingsService, IStorageLocationService storageLocation, StorageMigrationService migration)
    {
        _settingsService = settingsService;
        _storageLocation = storageLocation;
        _migration = migration;
        _selectedTheme = settingsService.Settings.Theme;
        _selectedFont = settingsService.Settings.EditorFont;
        _selectedFontSize = settingsService.Settings.EditorFontSize;
        _selectedLockTimeout = LockTimeoutOptions.FirstOrDefault(o => o.Seconds == settingsService.Settings.InactivityLockSeconds)
                              ?? LockTimeoutOptions[2];
        _privacyOverlayEnabled = settingsService.Settings.PrivacyOverlayEnabled;
        _selectedAutoSaveDelay = AutoSaveOptions.FirstOrDefault(o => o.DelayMs == settingsService.Settings.AutoSaveDelayMs)
                                ?? AutoSaveOptions[2];
        _readableLineLength = settingsService.Settings.ReadableLineLength;
        _selectedDateTimeFormat = settingsService.Settings.DateTimeFormat;
        _currentStoragePath = storageLocation.DataDirectory;
    }

    partial void OnSelectedThemeChanged(string value)
    {
        _settingsService.Settings.Theme = value;
        _settingsService.Save();
        ApplyTheme(value);
    }

    partial void OnSelectedFontChanged(string value)
    {
        _settingsService.Settings.EditorFont = value;
        _settingsService.Save();
    }

    partial void OnSelectedFontSizeChanged(int value)
    {
        _settingsService.Settings.EditorFontSize = value;
        _settingsService.Save();
    }

    partial void OnSelectedLockTimeoutChanged(LockTimeoutOption value)
    {
        _settingsService.Settings.InactivityLockSeconds = value.Seconds;
        _settingsService.Save();
        InactivityTimeoutChanged?.Invoke();
    }

    partial void OnPrivacyOverlayEnabledChanged(bool value)
    {
        _settingsService.Settings.PrivacyOverlayEnabled = value;
        _settingsService.Save();
    }

    partial void OnSelectedAutoSaveDelayChanged(AutoSaveOption value)
    {
        _settingsService.Settings.AutoSaveDelayMs = value.DelayMs;
        _settingsService.Save();
    }

    partial void OnReadableLineLengthChanged(bool value)
    {
        _settingsService.Settings.ReadableLineLength = value;
        _settingsService.Save();
    }

    partial void OnSelectedDateTimeFormatChanged(string value)
    {
        _settingsService.Settings.DateTimeFormat = value;
        _settingsService.Save();
    }

    private static void ApplyTheme(string theme)
    {
        if (Application.Current == null) return;

        Application.Current.RequestedThemeVariant = theme switch
        {
            "Light" => ThemeVariant.Light,
            "Dark" => ThemeVariant.Dark,
            _ => ThemeVariant.Default, // System
        };
    }

    [RelayCommand]
    private void Close()
    {
        IsVisible = false;
    }

    [RelayCommand]
    private void Open()
    {
        IsVisible = true;
    }

    [RelayCommand]
    private async Task ChangeStorageLocationAsync()
    {
        if (FolderPickerRequested == null) return;

        var path = await FolderPickerRequested.Invoke();
        if (string.IsNullOrWhiteSpace(path)) return;

        // Same location — nothing to do
        if (_migration.IsSameAsCurrentLocation(path))
        {
            DialogRequested?.Invoke(
                "Same Location",
                "This is already your current storage location.",
                new List<DialogButton>
                {
                    new() { Label = "OK", Result = "ok", Style = "primary" },
                },
                _ => { });
            return;
        }

        // Check write access
        if (!_migration.IsTargetWritable(path))
        {
            DialogRequested?.Invoke(
                "Cannot Write",
                "Soulpad does not have permission to write to this folder. Please choose a different location.",
                new List<DialogButton>
                {
                    new() { Label = "OK", Result = "ok", Style = "primary" },
                },
                _ => { });
            return;
        }

        // If user picks the default app directory, clear the custom location
        if (_migration.IsDefaultLocation(path))
        {
            _storageLocation.ClearCustomLocation();
            DialogRequested?.Invoke(
                "Restart Required",
                "Storage location has been reset to the default. Soulpad needs to restart to apply this change.",
                new List<DialogButton>
                {
                    new() { Label = "Restart Now", Result = "restart", Style = "primary" },
                },
                result =>
                {
                    if (result == "restart")
                        RestartRequested?.Invoke();
                });
            return;
        }

        // Check for existing Soulpad data at the target
        if (_migration.TargetHasExistingData(path))
        {
            DialogRequested?.Invoke(
                "Existing Data Found",
                $"This folder already contains Soulpad data. What would you like to do?\n\n" +
                "Use Existing — Switch to the journal already in this folder. Your current entries will remain at the old location.\n\n" +
                "Replace — Overwrite the data in this folder with your current entries.",
                new List<DialogButton>
                {
                    new() { Label = "Cancel", Result = "cancel", Style = "secondary" },
                    new() { Label = "Use Existing", Result = "adopt", Style = "secondary" },
                    new() { Label = "Replace", Result = "replace", Style = "danger" },
                },
                async result =>
                {
                    if (result == "cancel") return;

                    IsStorageBusy = true;
                    try
                    {
                        if (result == "adopt")
                        {
                            _migration.AdoptExistingData(path);
                        }
                        else if (result == "replace")
                        {
                            await _migration.ReplaceTargetDataAsync(path);
                        }

                        CurrentStoragePath = path;
                        PromptRestart();
                    }
                    catch (Exception ex)
                    {
                        DialogRequested?.Invoke(
                            "Migration Failed",
                            $"An error occurred while moving your data: {ex.Message}",
                            new List<DialogButton>
                            {
                                new() { Label = "OK", Result = "ok", Style = "primary" },
                            },
                            _ => { });
                    }
                    finally
                    {
                        IsStorageBusy = false;
                    }
                });
        }
        else
        {
            // Empty target — confirm and move
            DialogRequested?.Invoke(
                "Move Storage",
                $"Move your journal data to:\n{path}\n\nAll entries and settings will be moved to this folder. Soulpad will restart after the move completes.",
                new List<DialogButton>
                {
                    new() { Label = "Cancel", Result = "cancel", Style = "secondary" },
                    new() { Label = "Move", Result = "move", Style = "primary" },
                },
                async result =>
                {
                    if (result != "move") return;

                    IsStorageBusy = true;
                    try
                    {
                        await _migration.MoveDataToAsync(path);
                        CurrentStoragePath = path;
                        PromptRestart();
                    }
                    catch (Exception ex)
                    {
                        DialogRequested?.Invoke(
                            "Migration Failed",
                            $"An error occurred while moving your data: {ex.Message}",
                            new List<DialogButton>
                            {
                                new() { Label = "OK", Result = "ok", Style = "primary" },
                            },
                            _ => { });
                    }
                    finally
                    {
                        IsStorageBusy = false;
                    }
                });
        }
    }

    private void PromptRestart()
    {
        DialogRequested?.Invoke(
            "Restart Required",
            "Your journal data has been moved. Soulpad needs to restart to use the new location.",
            new List<DialogButton>
            {
                new() { Label = "Restart Now", Result = "restart", Style = "primary" },
            },
            result =>
            {
                if (result == "restart")
                    RestartRequested?.Invoke();
            });
    }
}
