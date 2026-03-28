using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using AvaloniaEdit;
using Soulpad.Services;
using Soulpad.ViewModels;

namespace Soulpad.Views;

public partial class EditorView : UserControl
{
    private TextEditor? _editor;
    private EditorViewModel? _viewModel;
    private bool _isUpdatingFromViewModel;
    private bool _highlighterInstalled;
    private MarkdownSyntaxHider? _syntaxHider;

    public EditorView()
    {
        InitializeComponent();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        _editor = this.FindControl<TextEditor>("MarkdownEditor");
        if (_editor != null)
        {
            _editor.TextChanged += OnEditorTextChanged;
            _editor.TextArea.AddHandler(
                Avalonia.Input.InputElement.KeyDownEvent,
                OnEditorKeyDown,
                Avalonia.Interactivity.RoutingStrategies.Tunnel);
            InstallMarkdownHighlighter();
        }

        var tagInput = this.FindControl<TextBox>("TagInput");
        if (tagInput != null)
        {
            tagInput.AddHandler(TextInputEvent, OnTagTextInput, Avalonia.Interactivity.RoutingStrategies.Tunnel);
            tagInput.KeyDown += OnTagInputKeyDown;
        }

        WireViewModel();
    }

    private void InstallMarkdownHighlighter()
    {
        if (_editor == null || _highlighterInstalled) return;

        _editor.TextArea.TextView.LineTransformers.Add(new MarkdownHighlighter());
        _syntaxHider = new MarkdownSyntaxHider(_editor.TextArea);
        _editor.TextArea.TextView.ElementGenerators.Add(_syntaxHider);
        _highlighterInstalled = true;
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        WireViewModel();
    }

    private void WireViewModel()
    {
        if (_editor == null) return;

        if (_viewModel != null)
        {
            _viewModel.FormatRequested -= OnFormatRequested;
            _viewModel.FocusRequested -= OnFocusRequested;
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        }

        _viewModel = DataContext as EditorViewModel;

        if (_viewModel != null)
        {
            _viewModel.FormatRequested += OnFormatRequested;
            _viewModel.FocusRequested += OnFocusRequested;
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
            SyncEditorText();
            _editor.FontFamily = new FontFamily(_viewModel.EditorFontFamily);
            _editor.FontSize = _viewModel.EditorFontSize;
        }
    }

    private void SyncEditorText()
    {
        if (_editor == null || _viewModel == null) return;

        _isUpdatingFromViewModel = true;
        try
        {
            _editor.Text = _viewModel.Body ?? string.Empty;
        }
        finally
        {
            _isUpdatingFromViewModel = false;
        }
    }

    private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(EditorViewModel.Body) && _editor != null && _viewModel != null)
        {
            if (_editor.Text != _viewModel.Body)
                SyncEditorText();
        }
        else if (e.PropertyName == nameof(EditorViewModel.EditorFontFamily) && _editor != null && _viewModel != null)
        {
            _editor.FontFamily = new FontFamily(_viewModel.EditorFontFamily);
        }
        else if (e.PropertyName == nameof(EditorViewModel.EditorFontSize) && _editor != null && _viewModel != null)
        {
            _editor.FontSize = _viewModel.EditorFontSize;
        }
    }

    private void OnEditorKeyDown(object? sender, KeyEventArgs e)
    {
        // Accept Ctrl on Windows/Linux and Cmd (Meta) on macOS
        if (e.KeyModifiers is not (KeyModifiers.Control or KeyModifiers.Meta)) return;

        switch (e.Key)
        {
            case Key.B:
                ToggleBold();
                e.Handled = true;
                break;
            case Key.I:
                ToggleItalic();
                e.Handled = true;
                break;
        }
    }

    private void OnCreateNewEntryClicked(object? sender, PointerPressedEventArgs e)
    {
        if (this.VisualRoot is Window window &&
            window.DataContext is Soulpad.ViewModels.MainWindowViewModel vm)
        {
            vm.NewEntryCommand.Execute(null);
        }
    }

    private void OnTagInputKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && _viewModel != null)
        {
            if (_viewModel.AddTagCommand.CanExecute(null))
                _viewModel.AddTagCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void OnTagTextInput(object? sender, TextInputEventArgs e)
    {
        if (e.Text != null && e.Text.Contains(' '))
        {
            e.Handled = true;
        }
    }

    private void OnEditorTextChanged(object? sender, EventArgs e)
    {
        if (_isUpdatingFromViewModel) return;
        if (_editor != null && _viewModel != null)
        {
            _viewModel.UpdateBodyFromEditor(_editor.Text);
        }
    }

    /// <summary>
    /// Counts how many consecutive '*' surround the current selection in the document.
    /// </summary>
    private int CountSurroundingAsterisks()
    {
        if (_editor == null) return 0;
        var doc = _editor.Document;
        var start = _editor.SelectionStart;
        var end = _editor.SelectionStart + _editor.SelectionLength;
        var count = 0;

        while (start - count - 1 >= 0 && end + count < doc.TextLength
               && doc.GetCharAt(start - count - 1) == '*'
               && doc.GetCharAt(end + count) == '*')
        {
            count++;
        }

        return count;
    }

    private void ToggleBold()
    {
        if (_editor == null) return;
        var doc = _editor.Document;
        var start = _editor.SelectionStart;
        var length = _editor.SelectionLength;
        var surrounding = CountSurroundingAsterisks();

        if (surrounding >= 2)
        {
            // Remove 2 asterisks from each side (bold off), keep any remaining (italic stays)
            doc.Remove(start + length, 2);
            doc.Remove(start - 2, 2);
            _editor.Select(start - 2, length);
        }
        else
        {
            if (length == 0)
            {
                var placeholder = "bold text";
                var insert = "**" + placeholder + "**";
                doc.Insert(_editor.CaretOffset, insert);
                _editor.Select(_editor.CaretOffset - placeholder.Length - 2, placeholder.Length);
            }
            else
            {
                doc.Insert(start + length, "**");
                doc.Insert(start, "**");
                _editor.Select(start + 2, length);
            }
        }

        _editor.Focus();
    }

    private void ToggleItalic()
    {
        if (_editor == null) return;
        var doc = _editor.Document;
        var start = _editor.SelectionStart;
        var length = _editor.SelectionLength;
        var surrounding = CountSurroundingAsterisks();

        if (surrounding == 1 || surrounding == 3)
        {
            // Remove 1 asterisk from each side (italic off), keep any remaining (bold stays)
            doc.Remove(start + length, 1);
            doc.Remove(start - 1, 1);
            _editor.Select(start - 1, length);
        }
        else if (surrounding == 2)
        {
            // Currently bold — add italic to make bold-italic (insert inside the **)
            doc.Insert(start + length, "*");
            doc.Insert(start, "*");
            _editor.Select(start + 1, length);
        }
        else
        {
            if (length == 0)
            {
                var placeholder = "italic text";
                var insert = "*" + placeholder + "*";
                doc.Insert(_editor.CaretOffset, insert);
                _editor.Select(_editor.CaretOffset - placeholder.Length - 1, placeholder.Length);
            }
            else
            {
                doc.Insert(start + length, "*");
                doc.Insert(start, "*");
                _editor.Select(start + 1, length);
            }
        }

        _editor.Focus();
    }

    private void OnFocusRequested()
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (_editor == null) return;
            _editor.CaretOffset = _editor.Document.TextLength;
            _editor.TextArea.Focus();
        }, DispatcherPriority.ApplicationIdle);
    }

    private void OnFormatRequested(string prefix, string suffix)
    {
        if (_editor == null) return;

        if (prefix == "**") { ToggleBold(); return; }
        if (prefix == "*") { ToggleItalic(); return; }

        var selection = _editor.SelectedText;
        var selectionStart = _editor.SelectionStart;

        if (string.IsNullOrEmpty(selection))
        {
            var placeholder = prefix switch
            {
                "## " => "Heading",
                "- " => "list item",
                _ => "text"
            };

            var insert = prefix + placeholder + suffix;
            _editor.Document.Insert(_editor.CaretOffset, insert);
            _editor.Select(_editor.CaretOffset - placeholder.Length - suffix.Length, placeholder.Length);
        }
        else
        {
            var replacement = prefix + selection + suffix;
            _editor.Document.Replace(selectionStart, selection.Length, replacement);
            _editor.Select(selectionStart + prefix.Length, selection.Length);
        }

        _editor.Focus();
    }
}
