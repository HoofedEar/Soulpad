using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Styling;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Soulpad.Helpers;
using Soulpad.Models;
using Soulpad.Services;

namespace Soulpad.ViewModels;

public partial class MainWindowViewModel : ViewModelBase
{
    private readonly IStorageService _storage;
    private readonly ICryptoService _crypto;
    private readonly ISettingsService _settingsService;
    private byte[]? _sessionKey;
    private List<JournalEntry> _entries = new();
    private bool _isRestoringSelection;
    private DispatcherTimer? _inactivityTimer;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowPrivacyOverlay))]
    private bool _isLocked = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowPrivacyOverlay))]
    private bool _isWindowActive = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowPrivacyOverlay))]
    private bool _requiresReauth;

    [ObservableProperty]
    private string _privacyPassword = string.Empty;

    [ObservableProperty]
    private string _privacyErrorMessage = string.Empty;

    [ObservableProperty]
    private bool _isPrivacyBusy;

    [ObservableProperty]
    private bool _isSidebarVisible = true;

    [ObservableProperty]
    private bool _isZenMode;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowPrivacyOverlay))]
    private bool _privacyOverlayEnabled = true;

    public bool ShowPrivacyOverlay => !IsLocked && (RequiresReauth || (PrivacyOverlayEnabled && !IsWindowActive));

    [ObservableProperty]
    private PasswordDialogViewModel? _passwordDialog;

    public SidebarViewModel Sidebar { get; }
    public EditorViewModel Editor { get; }
    public DialogViewModel Dialog { get; } = new();
    public SettingsViewModel Settings { get; }
    public CalendarViewModel Calendar { get; } = new();

    public event Action? CancelClose;
    public event Action? ForceClose;

    public MainWindowViewModel(IStorageService storage, ICryptoService crypto, ISettingsService settingsService,
        IStorageLocationService storageLocation, StorageMigrationService migration)
    {
        _storage = storage;
        _crypto = crypto;
        _settingsService = settingsService;

        Sidebar = new SidebarViewModel();
        Editor = new EditorViewModel(storage);
        Settings = new SettingsViewModel(settingsService, storageLocation, migration);

        Sidebar.EntrySelected += OnEntrySelected;
        Sidebar.DeleteRequested += OnSidebarDeleteRequested;
        Editor.EntryTitleChanged += OnEntryTitleChanged;
        Calendar.EntryNavigated += OnCalendarEntryNavigated;

        // Apply saved settings on startup
        ApplyTheme(settingsService.Settings.Theme);
        Editor.EditorFontFamily = settingsService.Settings.EditorFont;
        Editor.EditorFontSize = settingsService.Settings.EditorFontSize;
        PrivacyOverlayEnabled = settingsService.Settings.PrivacyOverlayEnabled;
        Editor.AutoSaveDelayMs = settingsService.Settings.AutoSaveDelayMs;
        Editor.ReadableLineLength = settingsService.Settings.ReadableLineLength;
        Editor.DateTimeFormat = settingsService.Settings.DateTimeFormat;
        Sidebar.DateTimeFormat = settingsService.Settings.DateTimeFormat;
        Calendar.DateTimeFormat = settingsService.Settings.DateTimeFormat;

        // React to settings changes
        settingsService.SettingsChanged += () =>
        {
            Editor.EditorFontFamily = settingsService.Settings.EditorFont;
            Editor.EditorFontSize = settingsService.Settings.EditorFontSize;
            PrivacyOverlayEnabled = settingsService.Settings.PrivacyOverlayEnabled;
            Editor.AutoSaveDelayMs = settingsService.Settings.AutoSaveDelayMs;
            Editor.ReadableLineLength = settingsService.Settings.ReadableLineLength;
            Editor.DateTimeFormat = settingsService.Settings.DateTimeFormat;
            Sidebar.DateTimeFormat = settingsService.Settings.DateTimeFormat;
            Calendar.DateTimeFormat = settingsService.Settings.DateTimeFormat;
        };

        Settings.InactivityTimeoutChanged += UpdateInactivityTimeout;

        Settings.DialogRequested += (title, message, buttons, callback) =>
        {
            Dialog.Show(title, message, buttons, callback);
        };

        Settings.RestartRequested += () =>
        {
            var exePath = Environment.ProcessPath;
            if (exePath != null)
                Process.Start(exePath);

            Environment.Exit(0);
        };

        ShowPasswordDialog();
    }

    private static void ApplyTheme(string theme)
    {
        if (Application.Current == null) return;
        Application.Current.RequestedThemeVariant = theme switch
        {
            "Light" => ThemeVariant.Light,
            "Dark" => ThemeVariant.Dark,
            _ => ThemeVariant.Default,
        };
    }

    private void ShowPasswordDialog(bool lockedDueToInactivity = false)
    {
        IsLocked = true;
        PasswordDialog = new PasswordDialogViewModel(_storage, OnUnlocked, lockedDueToInactivity);
    }

    private async void OnUnlocked(byte[] key)
    {
        _sessionKey = key;
        IsLocked = false;
        PasswordDialog = null;

        Editor.SetSessionKey(key);
        _entries = await _storage.LoadAllEntriesAsync(key);
        Sidebar.Refresh(_entries);

        StartInactivityTimer();
    }

    private void OnEntrySelected(JournalEntry? entry)
    {
        if (_isRestoringSelection) return;

        if (entry == null)
        {
            Editor.Clear();
            return;
        }

        if (Editor.IsDirty && Editor.HasEntry)
        {
            PromptSaveBeforeAction(() => Editor.LoadEntry(entry));
            return;
        }

        Editor.LoadEntry(entry);
    }

    [RelayCommand]
    private void NewEntry()
    {
        if (_sessionKey == null) return;

        if (Editor.IsDirty && Editor.HasEntry)
        {
            PromptSaveBeforeAction(CreateNewEntry);
            return;
        }

        CreateNewEntry();
    }

    private void CreateNewEntry()
    {
        var entry = new JournalEntry
        {
            Title = string.Empty,
            Body = string.Empty,
        };

        _entries.Add(entry);
        Sidebar.Refresh(_entries);
        Sidebar.SelectEntry(entry);
        Editor.LoadEntry(entry);
        Editor.RequestFocus();
    }

    [RelayCommand]
    private void DeleteEntry()
    {
        var selected = Sidebar.SelectedNode?.Entry;
        if (selected == null || _sessionKey == null) return;

        var title = string.IsNullOrWhiteSpace(selected.Title)
            ? $"\"{selected.CreatedAt.ToString(DateFormatHelper.ShortDateWithTime(_settingsService.Settings.DateTimeFormat))}\""
            : $"\"{selected.Title}\"";

        Dialog.Show(
            "Delete Entry",
            $"Are you sure you want to delete {title}? This cannot be undone.",
            new List<DialogButton>
            {
                new() { Label = "Cancel", Result = "cancel", Style = "secondary" },
                new() { Label = "Delete", Result = "delete", Style = "danger" },
            },
            async result =>
            {
                if (result == "delete")
                {
                    _entries.Remove(selected);
                    await _storage.DeleteEntryAsync(selected.Id);
                    Editor.Clear();
                    Sidebar.Refresh(_entries);
                }
            });
    }

    private void OnSidebarDeleteRequested(SidebarEntryNode node)
    {
        var entry = node.Entry;
        if (_sessionKey == null) return;

        var title = string.IsNullOrWhiteSpace(entry.Title)
            ? $"\"{entry.CreatedAt.ToString(DateFormatHelper.ShortDateWithTime(_settingsService.Settings.DateTimeFormat))}\""
            : $"\"{entry.Title}\"";

        Dialog.Show(
            "Delete Entry",
            $"Are you sure you want to delete {title}? This cannot be undone.",
            new List<DialogButton>
            {
                new() { Label = "Cancel", Result = "cancel", Style = "secondary" },
                new() { Label = "Delete", Result = "delete", Style = "danger" },
            },
            async result =>
            {
                if (result == "delete")
                {
                    _entries.Remove(entry);
                    await _storage.DeleteEntryAsync(entry.Id);
                    if (Editor.CurrentEntryId == entry.Id)
                        Editor.Clear();
                    Sidebar.Refresh(_entries);
                }
            });
    }

    [RelayCommand]
    private async Task SaveEntryAsync()
    {
        await Editor.SaveAsync();
        Sidebar.SelectedNode?.NotifyDisplayChanged();
    }

    [RelayCommand]
    private void ToggleSidebar()
    {
        IsSidebarVisible = !IsSidebarVisible;
    }

    [RelayCommand]
    private void ToggleZenMode()
    {
        if (!Editor.HasEntry && !IsZenMode) return;

        IsZenMode = !IsZenMode;
        if (IsZenMode)
            IsSidebarVisible = false;
        Editor.IsZenMode = IsZenMode;
        if (IsZenMode)
            Editor.RequestFocus();
    }

    [RelayCommand]
    private void OpenSettings()
    {
        Settings.IsVisible = true;
    }

    [RelayCommand]
    private void OpenCalendar()
    {
        Calendar.Open(_entries);
    }

    private void OnCalendarEntryNavigated(JournalEntry entry)
    {
        if (Editor.IsDirty && Editor.HasEntry)
        {
            PromptSaveBeforeAction(() =>
            {
                Editor.LoadEntry(entry);
                Sidebar.SelectEntry(entry);
            });
            return;
        }

        Editor.LoadEntry(entry);
        Sidebar.SelectEntry(entry);
    }

    public void HandleWindowClosing()
    {
        if (Editor.IsDirty && Editor.HasEntry)
        {
            CancelClose?.Invoke();
            PromptSaveBeforeAction(() => ForceClose?.Invoke());
        }
    }

    private void PromptSaveBeforeAction(Action onProceed)
    {
        Dialog.Show(
            "Unsaved Changes",
            "You have unsaved changes. Would you like to save them before continuing?",
            new List<DialogButton>
            {
                new() { Label = "Cancel", Result = "cancel", Style = "secondary" },
                new() { Label = "Discard", Result = "discard", Style = "secondary" },
                new() { Label = "Save", Result = "save", Style = "primary" },
            },
            async result =>
            {
                switch (result)
                {
                    case "save":
                        await Editor.SaveAsync();
                        Sidebar.SelectedNode?.NotifyDisplayChanged();
                        onProceed();
                        break;
                    case "discard":
                        Editor.DiscardChanges();
                        Sidebar.PreviousSelectedNode?.NotifyDisplayChanged();
                        onProceed();
                        break;
                    case "cancel":
                        RestoreSidebarSelection();
                        break;
                }
            });
    }

    private void RestoreSidebarSelection()
    {
        var currentId = Editor.CurrentEntryId;
        if (currentId == null) return;

        _isRestoringSelection = true;
        foreach (var year in Sidebar.YearNodes)
            foreach (var month in year.Months)
                foreach (var node in month.Entries)
                    if (node.Entry.Id == currentId)
                    {
                        Sidebar.SelectedNode = node;
                        _isRestoringSelection = false;
                        return;
                    }
        _isRestoringSelection = false;
    }

    private void OnEntryTitleChanged()
    {
        Sidebar.SelectedNode?.NotifyDisplayChanged();
    }

    public void Lock()
    {
        Lock(dueToInactivity: false);
    }

    private void Lock(bool dueToInactivity)
    {
        StopInactivityTimer();
        CloseOverlays();
        _sessionKey = null;
        _entries.Clear();
        Editor.Clear();
        Sidebar.YearNodes.Clear();
        ShowPasswordDialog(dueToInactivity);
    }

    private void CloseOverlays()
    {
        Settings.IsVisible = false;
        Calendar.IsVisible = false;
    }

    public void ResetInactivityTimer()
    {
        if (IsLocked) return;
        _inactivityTimer?.Stop();
        _inactivityTimer?.Start();
    }

    public void UpdateInactivityTimeout()
    {
        if (IsLocked) return;
        var seconds = _settingsService.Settings.InactivityLockSeconds;
        if (seconds <= 0)
        {
            StopInactivityTimer();
            return;
        }
        if (_inactivityTimer == null)
        {
            StartInactivityTimer();
            return;
        }
        _inactivityTimer.Interval = TimeSpan.FromSeconds(seconds);
        _inactivityTimer.Stop();
        _inactivityTimer.Start();
    }

    [RelayCommand]
    private async Task VerifyPrivacyPasswordAsync()
    {
        PrivacyErrorMessage = string.Empty;

        if (string.IsNullOrWhiteSpace(PrivacyPassword))
        {
            PrivacyErrorMessage = "Please enter your password.";
            return;
        }

        IsPrivacyBusy = true;
        try
        {
            var key = await _storage.VerifyPasswordAsync(PrivacyPassword);
            if (key != null)
            {
                RequiresReauth = false;
                PrivacyPassword = string.Empty;
                PrivacyErrorMessage = string.Empty;
                ResetInactivityTimer();
            }
            else
            {
                PrivacyErrorMessage = "Incorrect password.";
            }
        }
        finally
        {
            IsPrivacyBusy = false;
        }
    }

    private void StartInactivityTimer()
    {
        var seconds = _settingsService.Settings.InactivityLockSeconds;
        if (seconds <= 0) return;
        _inactivityTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(seconds) };
        _inactivityTimer.Tick += (_, _) =>
        {
            _inactivityTimer?.Stop();
            CloseOverlays();
            RequiresReauth = true;
        };
        _inactivityTimer.Start();
    }

    private void StopInactivityTimer()
    {
        _inactivityTimer?.Stop();
        _inactivityTimer = null;
    }
}
