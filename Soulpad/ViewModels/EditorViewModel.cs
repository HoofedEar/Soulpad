using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Soulpad.Helpers;
using Soulpad.Models;
using Soulpad.Services;

namespace Soulpad.ViewModels;

public partial class EditorViewModel : ViewModelBase
{
    private readonly IStorageService _storage;
    private JournalEntry? _entry;
    private byte[]? _sessionKey;
    private CancellationTokenSource? _autoSaveCts;
    private CancellationTokenSource? _saveStatusCts;
    private CancellationTokenSource? _zenSaveCts;

    // Snapshot of original values for discard
    private string _originalTitle = string.Empty;
    private string _originalBody = string.Empty;
    private List<string> _originalTags = new();

    private DateTime? _lastSavedAt;
    private CancellationTokenSource? _lastSavedRefreshCts;

    [ObservableProperty]
    private bool _isZenMode;

    [ObservableProperty]
    private bool _showZenSaveIndicator;

    [ObservableProperty]
    private string _editorFontFamily = AppSettings.DefaultEditorFont;

    [ObservableProperty]
    private int _editorFontSize = 15;

    [ObservableProperty]
    private int _autoSaveDelayMs = 3000;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EditorMaxWidth))]
    private bool _readableLineLength = true;

    [ObservableProperty]
    private string _dateTimeFormat = "12h";

    public double EditorMaxWidth => ReadableLineLength ? 750 : double.PositiveInfinity;

    [ObservableProperty]
    private string _title = string.Empty;

    [ObservableProperty]
    private string _body = string.Empty;

    [ObservableProperty]
    private string _newTag = string.Empty;

    [ObservableProperty]
    private string _dateDisplay = string.Empty;

    [ObservableProperty]
    private string _statsDisplay = string.Empty;

    [ObservableProperty]
    private string _titleWatermark = "Entry title...";

    [ObservableProperty]
    private bool _hasEntry;

    [ObservableProperty]
    private bool _isDirty;

    [ObservableProperty]
    private string _saveStatus = string.Empty;

    [ObservableProperty]
    private string _lastSavedDisplay = string.Empty;

    public ObservableCollection<string> Tags { get; } = new();

    /// <summary>
    /// Raised when the ViewModel wants to apply a formatting action in the editor.
    /// The view subscribes to this to manipulate the TextEditor's selection.
    /// </summary>
    public event Action<string, string>? FormatRequested;

    /// <summary>
    /// Raised when the entry title changes, so the sidebar can update.
    /// </summary>
    public event Action? EntryTitleChanged;
    public event Action? FocusRequested;
    public void RequestFocus() => FocusRequested?.Invoke();

    public EditorViewModel(IStorageService storage)
    {
        _storage = storage;
    }

    public Guid? CurrentEntryId => _entry?.Id;

    public void SetSessionKey(byte[] key)
    {
        _sessionKey = key;
    }

    public void LoadEntry(JournalEntry entry)
    {
        if (_entry != null && IsDirty)
            _ = SaveAsync();

        _entry = entry;
        if (entry.Title.Length > 50)
            entry.Title = entry.Title[..50];
        Title = entry.Title;
        Body = entry.Body;
        DateDisplay = entry.CreatedAt.ToString(DateFormatHelper.FullDate(DateTimeFormat));
        TitleWatermark = entry.CreatedAt.ToString(DateFormatHelper.ShortDateWithTime(DateTimeFormat));
        HasEntry = true;
        IsDirty = false;
        UpdateStats();

        SaveStatus = string.Empty;
        _lastSavedAt = entry.ModifiedAt != entry.CreatedAt ? entry.ModifiedAt : null;
        RefreshLastSavedDisplay();

        // Snapshot original values for discard
        _originalTitle = entry.Title;
        _originalBody = entry.Body;
        _originalTags = new List<string>(entry.Tags);

        Tags.Clear();
        foreach (var tag in entry.Tags)
            Tags.Add(tag);
    }

    public void DiscardChanges()
    {
        _autoSaveCts?.Cancel();

        if (_entry != null)
        {
            // Restore the model to its original state
            _entry.Title = _originalTitle;
            _entry.Body = _originalBody;
            _entry.Tags = new List<string>(_originalTags);

            // Restore the VM properties
            Title = _originalTitle;
            Body = _originalBody;

            Tags.Clear();
            foreach (var tag in _originalTags)
                Tags.Add(tag);

            EntryTitleChanged?.Invoke();
        }

        IsDirty = false;
    }

    public void Clear()
    {
        _autoSaveCts?.Cancel();
        _entry = null;
        Title = string.Empty;
        Body = string.Empty;
        DateDisplay = string.Empty;
        TitleWatermark = "Entry title...";
        HasEntry = false;
        IsDirty = false;
        StatsDisplay = string.Empty;

        SaveStatus = string.Empty;
        _lastSavedAt = null;
        _lastSavedRefreshCts?.Cancel();
        LastSavedDisplay = string.Empty;
        Tags.Clear();
    }

    partial void OnDateTimeFormatChanged(string value)
    {
        if (_entry != null)
        {
            DateDisplay = _entry.CreatedAt.ToString(DateFormatHelper.FullDate(value));
            TitleWatermark = _entry.CreatedAt.ToString(DateFormatHelper.ShortDateWithTime(value));
        }

        if (_lastSavedAt != null)
            LastSavedDisplay = FormatLastSaved(_lastSavedAt.Value);
    }

    partial void OnTitleChanged(string value)
    {
        if (value.Length > 50)
        {
            Title = value[..50];
            return;
        }

        if (_entry != null)
        {
            _entry.Title = value;
            MarkDirty();
            EntryTitleChanged?.Invoke();
        }
    }

    partial void OnBodyChanged(string value)
    {
        if (_entry != null)
        {
            _entry.Body = value;
            MarkDirty();
        }
    }

    /// <summary>
    /// Called from the view when the AvaloniaEdit text changes.
    /// </summary>
    public void UpdateBodyFromEditor(string text)
    {
        if (_entry != null && text != _entry.Body)
        {
            _entry.Body = text;
            // Update backing field without triggering OnBodyChanged again
#pragma warning disable MVVMTK0034
            SetProperty(ref _body, text, nameof(Body));
#pragma warning restore MVVMTK0034
            MarkDirty();
        }
    }

    private void MarkDirty()
    {
        IsDirty = true;
        SaveStatus = "Unsaved changes";
        UpdateStats();
        ScheduleAutoSave();
    }

    private void UpdateStats()
    {
        var text = _entry?.Body ?? string.Empty;
        var chars = text.Length - Services.MarkdownSyntaxHider.CountSyntaxChars(text);
        var words = 0;
        if (text.Length > 0)
        {
            var inWord = false;
            foreach (var c in text)
            {
                if (char.IsWhiteSpace(c))
                    inWord = false;
                else if (!inWord)
                {
                    words++;
                    inWord = true;
                }
            }
        }
        StatsDisplay = $"{words} words  {chars} chars";
    }

    private void ScheduleAutoSave()
    {
        _autoSaveCts?.Cancel();

        if (AutoSaveDelayMs <= 0) return;

        _autoSaveCts = new CancellationTokenSource();
        var token = _autoSaveCts.Token;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(AutoSaveDelayMs, token);
                if (!token.IsCancellationRequested)
                    await SaveAsync();
            }
            catch (TaskCanceledException) { }
        }, token);
    }

    [RelayCommand]
    private void FormatBold()
    {
        FormatRequested?.Invoke("**", "**");
    }

    [RelayCommand]
    private void FormatItalic()
    {
        FormatRequested?.Invoke("*", "*");
    }

    [RelayCommand]
    private void FormatHeading()
    {
        FormatRequested?.Invoke("## ", "");
    }

    [RelayCommand]
    private void FormatList()
    {
        FormatRequested?.Invoke("- ", "");
    }

    [RelayCommand]
    public async Task SaveAsync()
    {
        if (_entry == null || _sessionKey == null || !IsDirty)
            return;

        _entry.ModifiedAt = DateTime.Now;
        await _storage.SaveEntryAsync(_entry, _sessionKey);
        IsDirty = false;
        SaveStatus = "Saved";
        _lastSavedAt = _entry.ModifiedAt;
        RefreshLastSavedDisplay();
        ScheduleSaveStatusClear();
        if (IsZenMode) ShowZenSaved();
    }

    partial void OnIsZenModeChanged(bool value)
    {
        if (!value)
        {
            _zenSaveCts?.Cancel();
            ShowZenSaveIndicator = false;
        }
    }

    private void ShowZenSaved()
    {
        _zenSaveCts?.Cancel();
        _zenSaveCts = new CancellationTokenSource();
        var token = _zenSaveCts.Token;
        ShowZenSaveIndicator = true;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(3000, token);
                if (!token.IsCancellationRequested)
                    ShowZenSaveIndicator = false;
            }
            catch (TaskCanceledException) { }
        }, token);
    }

    private void ScheduleSaveStatusClear()
    {
        _saveStatusCts?.Cancel();
        _saveStatusCts = new CancellationTokenSource();
        var token = _saveStatusCts.Token;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(3000, token);
                if (!token.IsCancellationRequested)
                    SaveStatus = string.Empty;
            }
            catch (TaskCanceledException) { }
        }, token);
    }

    [RelayCommand]
    private void AddTag()
    {
        var tag = NewTag.Trim();
        if (!string.IsNullOrEmpty(tag) && _entry != null && !Tags.Contains(tag))
        {
            Tags.Add(tag);
            _entry.Tags.Add(tag);
            NewTag = string.Empty;
            MarkDirty();
        }
    }

    [RelayCommand]
    private void RemoveTag(string tag)
    {
        if (_entry != null)
        {
            Tags.Remove(tag);
            _entry.Tags.Remove(tag);
            MarkDirty();
        }
    }

    private void RefreshLastSavedDisplay()
    {
        _lastSavedRefreshCts?.Cancel();

        if (_lastSavedAt == null)
        {
            LastSavedDisplay = string.Empty;
            return;
        }

        LastSavedDisplay = FormatLastSaved(_lastSavedAt.Value);
        ScheduleLastSavedRefresh();
    }

    private string FormatLastSaved(DateTime savedAt)
    {
        var now = DateTime.Now;

        if (savedAt.Date != now.Date)
            return $"Last saved: {savedAt.ToString(DateFormatHelper.DateTimeStamp(DateTimeFormat))}";

        var elapsed = now - savedAt;

        if (elapsed.TotalSeconds < 10)
            return "Last saved: just now";
        if (elapsed.TotalSeconds < 60)
            return "Last saved: seconds ago";
        if (elapsed.TotalMinutes < 2)
            return "Last saved: 1 minute ago";
        if (elapsed.TotalMinutes < 60)
            return $"Last saved: {(int)elapsed.TotalMinutes} minutes ago";
        if (elapsed.TotalHours < 2)
            return "Last saved: 1 hour ago";
        return $"Last saved: {(int)elapsed.TotalHours} hours ago";
    }

    private void ScheduleLastSavedRefresh()
    {
        _lastSavedRefreshCts?.Cancel();
        _lastSavedRefreshCts = new CancellationTokenSource();
        var token = _lastSavedRefreshCts.Token;

        _ = Task.Run(async () =>
        {
            try
            {
                while (!token.IsCancellationRequested && _lastSavedAt != null)
                {
                    await Task.Delay(30000, token);
                    if (!token.IsCancellationRequested && _lastSavedAt != null)
                        LastSavedDisplay = FormatLastSaved(_lastSavedAt.Value);
                }
            }
            catch (TaskCanceledException) { }
        }, token);
    }
}
