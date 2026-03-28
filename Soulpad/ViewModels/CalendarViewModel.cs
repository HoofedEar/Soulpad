using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Soulpad.Helpers;
using Soulpad.Models;

namespace Soulpad.ViewModels;

public partial class CalendarViewModel : ViewModelBase
{
    private List<JournalEntry> _entries = new();

    public string DateTimeFormat { get; set; } = "12h";

    [ObservableProperty]
    private bool _isVisible;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MonthYearLabel))]
    private int _displayMonth = DateTime.Today.Month;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MonthYearLabel))]
    private int _displayYear = DateTime.Today.Year;

    [ObservableProperty]
    private CalendarDayCell? _selectedDay;

    [ObservableProperty]
    private string _selectedDayLabel = string.Empty;

    [ObservableProperty]
    private bool _hasSelectedDay;

    public string MonthYearLabel =>
        $"{CultureInfo.CurrentCulture.DateTimeFormat.GetMonthName(DisplayMonth)} {DisplayYear}";

    public ObservableCollection<CalendarDayCell> DayCells { get; } = new();
    public ObservableCollection<CalendarEntryItem> SelectedDayEntries { get; } = new();

    public event Action<JournalEntry>? EntryNavigated;

    public void Open(List<JournalEntry> entries)
    {
        _entries = entries;
        DisplayMonth = DateTime.Today.Month;
        DisplayYear = DateTime.Today.Year;
        SelectedDay = null;
        HasSelectedDay = false;
        SelectedDayEntries.Clear();
        BuildCalendarGrid();

        var todayCell = DayCells.FirstOrDefault(c => c.IsToday);
        if (todayCell != null)
            SelectDay(todayCell);

        IsVisible = true;
    }

    [RelayCommand]
    private void Close() => IsVisible = false;

    [RelayCommand]
    private void PreviousMonth()
    {
        if (DisplayMonth == 1)
        {
            DisplayMonth = 12;
            DisplayYear--;
        }
        else
        {
            DisplayMonth--;
        }
        BuildCalendarGrid();
    }

    [RelayCommand]
    private void NextMonth()
    {
        if (DisplayMonth == 12)
        {
            DisplayMonth = 1;
            DisplayYear++;
        }
        else
        {
            DisplayMonth++;
        }
        BuildCalendarGrid();
    }

    [RelayCommand]
    private void PreviousYear()
    {
        DisplayYear--;
        BuildCalendarGrid();
    }

    [RelayCommand]
    private void NextYear()
    {
        DisplayYear++;
        BuildCalendarGrid();
    }

    [RelayCommand]
    private void GoToToday()
    {
        DisplayMonth = DateTime.Today.Month;
        DisplayYear = DateTime.Today.Year;
        BuildCalendarGrid();
    }

    [RelayCommand]
    private void SelectDay(CalendarDayCell cell)
    {
        if (!cell.IsCurrentMonth) return;

        // Update selected state
        if (SelectedDay != null)
            SelectedDay.IsSelected = false;

        cell.IsSelected = true;
        SelectedDay = cell;
        HasSelectedDay = true;
        SelectedDayLabel = cell.Date.ToString("MMMM d, yyyy");

        // Populate entry list
        SelectedDayEntries.Clear();
        var dayEntries = _entries
            .Where(e => e.CreatedAt.Date == cell.Date.Date)
            .OrderBy(e => e.CreatedAt)
            .Select(e => new CalendarEntryItem(e, DateTimeFormat));

        foreach (var item in dayEntries)
            SelectedDayEntries.Add(item);
    }

    [RelayCommand]
    private void OpenEntry(CalendarEntryItem item)
    {
        IsVisible = false;
        EntryNavigated?.Invoke(item.Entry);
    }

    private void BuildCalendarGrid()
    {
        // Clear selection state
        SelectedDay = null;
        HasSelectedDay = false;
        SelectedDayEntries.Clear();

        // Count entries per day for this month
        var entryCounts = _entries
            .Where(e => e.CreatedAt.Year == DisplayYear && e.CreatedAt.Month == DisplayMonth)
            .GroupBy(e => e.CreatedAt.Date)
            .ToDictionary(g => g.Key, g => g.Count());

        var firstOfMonth = new DateTime(DisplayYear, DisplayMonth, 1);
        var daysInMonth = DateTime.DaysInMonth(DisplayYear, DisplayMonth);
        var startDayOfWeek = (int)firstOfMonth.DayOfWeek; // 0=Sunday

        DayCells.Clear();

        // Empty placeholders for leading days
        for (var i = 0; i < startDayOfWeek; i++)
            DayCells.Add(CalendarDayCell.Empty);

        // Current month days
        var today = DateTime.Today;
        for (var day = 1; day <= daysInMonth; day++)
        {
            var date = new DateTime(DisplayYear, DisplayMonth, day);
            var isToday = date == today;
            entryCounts.TryGetValue(date, out var count);
            DayCells.Add(new CalendarDayCell(date, true, isToday, count));
        }

        // Trailing placeholders to fill remaining row
        var remaining = 42 - DayCells.Count;
        for (var i = 0; i < remaining; i++)
            DayCells.Add(CalendarDayCell.Empty);
    }
}

public partial class CalendarDayCell : ObservableObject
{
    public static CalendarDayCell Empty { get; } = new();

    public DateTime Date { get; }
    public int Day => Date.Day;
    public bool IsCurrentMonth { get; }
    public bool IsToday { get; }
    public int EntryCount { get; }
    public bool HasEntries => EntryCount > 0;
    public bool IsEmpty { get; }

    [ObservableProperty]
    private bool _isSelected;

    private CalendarDayCell()
    {
        IsEmpty = true;
    }

    public CalendarDayCell(DateTime date, bool isCurrentMonth, bool isToday, int entryCount)
    {
        Date = date;
        IsCurrentMonth = isCurrentMonth;
        IsToday = isToday;
        EntryCount = entryCount;
    }
}

public class CalendarEntryItem
{
    public JournalEntry Entry { get; }
    private readonly string _dateTimeFormat;

    public string DisplayTitle => string.IsNullOrWhiteSpace(Entry.Title)
        ? Entry.CreatedAt.ToString(DateFormatHelper.ShortDateWithTime(_dateTimeFormat))
        : Entry.Title;

    public string TimeHint => Entry.CreatedAt.ToString(DateFormatHelper.Time(_dateTimeFormat));

    public CalendarEntryItem(JournalEntry entry, string dateTimeFormat = "12h")
    {
        Entry = entry;
        _dateTimeFormat = dateTimeFormat;
    }
}
