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

public partial class SidebarViewModel : ViewModelBase
{
    [ObservableProperty]
    private SidebarEntryNode? _selectedNode;

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private bool _noResults;

    private string _dateTimeFormat = "12h";

    public string DateTimeFormat
    {
        get => _dateTimeFormat;
        set
        {
            if (_dateTimeFormat == value) return;
            _dateTimeFormat = value;
            // Refresh display for all visible entries
            foreach (var year in YearNodes)
                foreach (var month in year.Months)
                    foreach (var entry in month.Entries)
                    {
                        entry.DateTimeFormat = value;
                        entry.NotifyDisplayChanged();
                    }
        }
    }

    private List<JournalEntry> _allEntries = new();

    public ObservableCollection<SidebarYearNode> YearNodes { get; } = new();

    public SidebarEntryNode? PreviousSelectedNode { get; private set; }

    partial void OnSelectedNodeChanged(SidebarEntryNode? oldValue, SidebarEntryNode? newValue)
    {
        PreviousSelectedNode = oldValue;
        EntrySelected?.Invoke(newValue?.Entry);
    }

    partial void OnSearchTextChanged(string value)
    {
        BuildTree(_allEntries, value);
    }

    public event Action<JournalEntry?>? EntrySelected;
    public event Action<SidebarEntryNode>? DeleteRequested;

    [RelayCommand]
    private void RequestDelete(SidebarEntryNode node)
    {
        DeleteRequested?.Invoke(node);
    }

    public void Refresh(List<JournalEntry> entries)
    {
        _allEntries = entries;
        BuildTree(entries, SearchText);
    }

    private void BuildTree(List<JournalEntry> entries, string filter)
    {
        var previousSelectedId = SelectedNode?.Entry.Id;

        // Snapshot collapsed state before clearing
        var collapsedYears = new HashSet<int>();
        var collapsedMonths = new HashSet<(int, string)>();
        foreach (var year in YearNodes)
        {
            if (!year.IsExpanded) collapsedYears.Add(year.Year);
            foreach (var month in year.Months)
                if (!month.IsExpanded) collapsedMonths.Add((year.Year, month.Month));
        }

        YearNodes.Clear();

        var filtered = entries.AsEnumerable();
        if (!string.IsNullOrWhiteSpace(filter))
        {
            var term = filter.Trim();
            filtered = filtered.Where(e =>
                e.Title.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                e.Body.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                e.Tags.Any(t => t.Contains(term, StringComparison.OrdinalIgnoreCase)));
        }

        var grouped = filtered
            .OrderByDescending(e => e.CreatedAt)
            .GroupBy(e => e.CreatedAt.Year);

        foreach (var yearGroup in grouped)
        {
            var yearNode = new SidebarYearNode(yearGroup.Key);
            if (collapsedYears.Contains(yearNode.Year))
                yearNode.IsExpanded = false;

            var monthGroups = yearGroup.GroupBy(e => e.CreatedAt.Month);
            foreach (var monthGroup in monthGroups.OrderByDescending(g => g.Key))
            {
                var monthName = CultureInfo.CurrentCulture.DateTimeFormat.GetMonthName(monthGroup.Key);
                var monthNode = new SidebarMonthNode(monthName);
                if (collapsedMonths.Contains((yearNode.Year, monthName)))
                    monthNode.IsExpanded = false;

                foreach (var entry in monthGroup.OrderByDescending(e => e.CreatedAt))
                {
                    var entryNode = new SidebarEntryNode(entry) { DateTimeFormat = _dateTimeFormat };
                    monthNode.Entries.Add(entryNode);
                }

                yearNode.Months.Add(monthNode);
            }

            YearNodes.Add(yearNode);
        }

        NoResults = YearNodes.Count == 0 && !string.IsNullOrWhiteSpace(filter);

        // Re-select previously selected entry if it still exists
        if (previousSelectedId != null)
        {
            foreach (var year in YearNodes)
                foreach (var month in year.Months)
                    foreach (var entry in month.Entries)
                        if (entry.Entry.Id == previousSelectedId)
                        {
                            SelectedNode = entry;
                            return;
                        }
        }
    }

    public void SelectEntry(JournalEntry entry)
    {
        foreach (var year in YearNodes)
            foreach (var month in year.Months)
                foreach (var node in month.Entries)
                    if (node.Entry.Id == entry.Id)
                    {
                        SelectedNode = node;
                        return;
                    }
    }
}

public partial class SidebarYearNode : ObservableObject
{
    public int Year { get; }
    public string Header => Year.ToString();
    public ObservableCollection<SidebarMonthNode> Months { get; } = new();

    [ObservableProperty]
    private bool _isExpanded = true;

    public SidebarYearNode(int year) => Year = year;
}

public partial class SidebarMonthNode : ObservableObject
{
    public string Month { get; }
    public string Header => Month;
    public ObservableCollection<SidebarEntryNode> Entries { get; } = new();

    [ObservableProperty]
    private bool _isExpanded = true;

    public SidebarMonthNode(string month) => Month = month;
}

public partial class SidebarEntryNode : ObservableObject
{
    public JournalEntry Entry { get; }
    public string DateTimeFormat { get; set; } = "12h";

    public string DisplayTitle => string.IsNullOrWhiteSpace(Entry.Title)
        ? Entry.CreatedAt.ToString(DateFormatHelper.ShortDateWithTime(DateTimeFormat))
        : Entry.Title;

    public string DateHint => Entry.CreatedAt.ToString("MMM d");

    public SidebarEntryNode(JournalEntry entry) => Entry = entry;

    public void NotifyDisplayChanged() => OnPropertyChanged(nameof(DisplayTitle));
}
