using System.Collections.Generic;
using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using AvaloniaEdit.Document;
using AvaloniaEdit.Editing;
using AvaloniaEdit.Rendering;

namespace Soulpad.Services;

/// <summary>
/// Hides markdown syntax characters (**, *, ##, `) when the caret is not on that line.
/// Uses a custom VisualLineElementGenerator to replace markers with zero-width elements.
/// </summary>
public class MarkdownSyntaxHider : VisualLineElementGenerator
{
    private readonly TextArea _textArea;
    private int _caretLine = -1;

    // Regions to hide: (startOffset, length) pairs computed per redraw
    private readonly List<(int offset, int length)> _hideRegions = new();

    private static readonly Regex BoldItalicPattern = new(@"\*\*\*(.+?)\*\*\*", RegexOptions.Compiled);
    private static readonly Regex BoldPattern = new(@"(?<!\*)\*\*(?!\*)(.+?)(?<!\*)\*\*(?!\*)", RegexOptions.Compiled);
    private static readonly Regex ItalicPattern = new(@"(?<!\*)\*(?!\*)(.+?)(?<!\*)\*(?!\*)", RegexOptions.Compiled);
    private static readonly Regex HeadingPattern = new(@"^(#{1,6})\s", RegexOptions.Compiled);
    private static readonly Regex InlineCodePattern = new(@"`([^`]+)`", RegexOptions.Compiled);

    public MarkdownSyntaxHider(TextArea textArea)
    {
        _textArea = textArea;
        _textArea.Caret.PositionChanged += (_, _) =>
        {
            var newLine = _textArea.Caret.Line;
            if (newLine != _caretLine)
            {
                _caretLine = newLine;
                _textArea.TextView.Redraw();
            }
        };
    }

    public override void StartGeneration(ITextRunConstructionContext context)
    {
        base.StartGeneration(context);
        RebuildHideRegions(context);
    }

    private void RebuildHideRegions(ITextRunConstructionContext context)
    {
        _hideRegions.Clear();
        _caretLine = _textArea.Caret.Line;

        var document = context.Document;
        for (int lineNumber = 1; lineNumber <= document.LineCount; lineNumber++)
        {
            if (lineNumber == _caretLine) continue; // Don't hide on active line

            var line = document.GetLineByNumber(lineNumber);
            var lineText = document.GetText(line.Offset, line.Length);

            // Headings: hide "## " prefix
            var headingMatch = HeadingPattern.Match(lineText);
            if (headingMatch.Success)
            {
                _hideRegions.Add((line.Offset, headingMatch.Length));
                continue;
            }

            // Bold Italic: hide *** on each side
            foreach (Match match in BoldItalicPattern.Matches(lineText))
            {
                _hideRegions.Add((line.Offset + match.Index, 3)); // opening ***
                _hideRegions.Add((line.Offset + match.Index + match.Length - 3, 3)); // closing ***
            }

            // Bold: hide ** on each side
            foreach (Match match in BoldPattern.Matches(lineText))
            {
                _hideRegions.Add((line.Offset + match.Index, 2)); // opening **
                _hideRegions.Add((line.Offset + match.Index + match.Length - 2, 2)); // closing **
            }

            // Italic: hide * on each side
            foreach (Match match in ItalicPattern.Matches(lineText))
            {
                _hideRegions.Add((line.Offset + match.Index, 1)); // opening *
                _hideRegions.Add((line.Offset + match.Index + match.Length - 1, 1)); // closing *
            }

            // Inline code: hide ` on each side
            foreach (Match match in InlineCodePattern.Matches(lineText))
            {
                _hideRegions.Add((line.Offset + match.Index, 1)); // opening `
                _hideRegions.Add((line.Offset + match.Index + match.Length - 1, 1)); // closing `
            }
        }

        _hideRegions.Sort((a, b) => a.offset.CompareTo(b.offset));
    }

    public override int GetFirstInterestedOffset(int startOffset)
    {
        foreach (var (offset, _) in _hideRegions)
        {
            if (offset >= startOffset)
                return offset;
        }
        return -1;
    }

    /// <summary>
    /// Counts the total number of markdown syntax characters that would be hidden.
    /// </summary>
    public static int CountSyntaxChars(string text)
    {
        var count = 0;
        foreach (var lineText in text.Split('\n'))
        {
            var trimmed = lineText.TrimEnd('\r');

            var headingMatch = HeadingPattern.Match(trimmed);
            if (headingMatch.Success)
            {
                count += headingMatch.Length;
                continue;
            }

            foreach (Match m in BoldItalicPattern.Matches(trimmed))
                count += 6; // *** on each side
            foreach (Match m in BoldPattern.Matches(trimmed))
                count += 4; // ** on each side
            foreach (Match m in ItalicPattern.Matches(trimmed))
                count += 2; // * on each side
            foreach (Match m in InlineCodePattern.Matches(trimmed))
                count += 2; // ` on each side
        }
        return count;
    }

    public override VisualLineElement? ConstructElement(int offset)
    {
        foreach (var (regionOffset, length) in _hideRegions)
        {
            if (regionOffset == offset)
            {
                return new HiddenTextElement(length);
            }
        }
        return null;
    }
}

/// <summary>
/// A visual line element that takes up document characters but renders with zero width.
/// </summary>
public class HiddenTextElement : VisualLineElement
{
    public HiddenTextElement(int documentLength)
        : base(visualLength: 1, documentLength: documentLength)
    {
    }

    public override TextRun CreateTextRun(int startVisualColumn, ITextRunConstructionContext context)
    {
        // Create a text run with zero-width characters
        var properties = new VisualLineElementTextRunProperties(context.GlobalTextRunProperties);
        properties.SetFontRenderingEmSize(0.001);
        properties.SetForegroundBrush(Brushes.Transparent);

        return new TextCharacters(new string(' ', 1), properties);
    }
}
