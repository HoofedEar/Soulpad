using System.Text.RegularExpressions;
using Avalonia.Media;
using AvaloniaEdit.Document;
using AvaloniaEdit.Rendering;

namespace Soulpad.Services;

/// <summary>
/// Applies visual styling to markdown content in AvaloniaEdit.
/// Bold text gets bold weight, italic gets italic style, headings get larger font, etc.
/// Syntax characters are dimmed on the active line (they're hidden entirely on other lines
/// by MarkdownSyntaxHider).
/// </summary>
public class MarkdownHighlighter : DocumentColorizingTransformer
{
    private static readonly Regex BoldItalicPattern = new(@"\*\*\*(.+?)\*\*\*", RegexOptions.Compiled);
    private static readonly Regex BoldPattern = new(@"(?<!\*)\*\*(?!\*)(.+?)(?<!\*)\*\*(?!\*)", RegexOptions.Compiled);
    private static readonly Regex ItalicPattern = new(@"(?<!\*)\*(?!\*)(.+?)(?<!\*)\*(?!\*)", RegexOptions.Compiled);
    private static readonly Regex HeadingPattern = new(@"^(#{1,6})\s+(.+)$", RegexOptions.Compiled);
    private static readonly Regex BulletPattern = new(@"^(\s*[-*+])\s", RegexOptions.Compiled);
    private static readonly Regex NumberedListPattern = new(@"^(\s*\d+\.)\s", RegexOptions.Compiled);
    private static readonly Regex InlineCodePattern = new(@"`([^`]+)`", RegexOptions.Compiled);

    private static readonly IBrush SyntaxDimBrush = new SolidColorBrush(Color.Parse("#C0B0A0"));
    private static readonly IBrush CodeBgBrush = new SolidColorBrush(Color.Parse("#20000000"));
    private static readonly IBrush HeadingBrush = new SolidColorBrush(Color.Parse("#D4A830"));
    private static readonly IBrush BulletBrush = new SolidColorBrush(Color.Parse("#E88C30"));

    protected override void ColorizeLine(DocumentLine line)
    {
        var lineText = CurrentContext.Document.GetText(line);
        var lineStart = line.Offset;

        // Headings
        var headingMatch = HeadingPattern.Match(lineText);
        if (headingMatch.Success)
        {
            var hashLength = headingMatch.Groups[1].Length;
            var fontSize = hashLength switch
            {
                1 => 26.0,
                2 => 22.0,
                3 => 18.0,
                _ => 16.0,
            };

            // Dim the hash marks
            ChangeLinePart(lineStart, lineStart + hashLength + 1, element =>
            {
                element.TextRunProperties.SetForegroundBrush(SyntaxDimBrush);
            });

            // Style the heading text
            ChangeLinePart(lineStart + hashLength + 1, lineStart + lineText.Length, element =>
            {
                element.TextRunProperties.SetTypeface(new Typeface(element.TextRunProperties.Typeface.FontFamily, FontStyle.Normal, FontWeight.Bold));
                element.TextRunProperties.SetFontRenderingEmSize(fontSize);
                element.TextRunProperties.SetForegroundBrush(HeadingBrush);
            });
            return;
        }

        // Bullet points
        var bulletMatch = BulletPattern.Match(lineText);
        if (bulletMatch.Success)
        {
            ChangeLinePart(lineStart, lineStart + bulletMatch.Groups[1].Length, element =>
            {
                element.TextRunProperties.SetForegroundBrush(BulletBrush);
                element.TextRunProperties.SetTypeface(new Typeface(element.TextRunProperties.Typeface.FontFamily, FontStyle.Normal, FontWeight.Bold));
            });
        }

        // Numbered list
        var numberedMatch = NumberedListPattern.Match(lineText);
        if (numberedMatch.Success)
        {
            ChangeLinePart(lineStart, lineStart + numberedMatch.Groups[1].Length, element =>
            {
                element.TextRunProperties.SetForegroundBrush(BulletBrush);
                element.TextRunProperties.SetTypeface(new Typeface(element.TextRunProperties.Typeface.FontFamily, FontStyle.Normal, FontWeight.Bold));
            });
        }

        // Bold Italic (***text***)
        foreach (Match match in BoldItalicPattern.Matches(lineText))
        {
            var contentStart = lineStart + match.Groups[1].Index;
            var contentEnd = contentStart + match.Groups[1].Length;

            // Dim the *** markers
            ChangeLinePart(lineStart + match.Index, contentStart, element =>
            {
                element.TextRunProperties.SetForegroundBrush(SyntaxDimBrush);
            });
            ChangeLinePart(contentEnd, lineStart + match.Index + match.Length, element =>
            {
                element.TextRunProperties.SetForegroundBrush(SyntaxDimBrush);
            });

            // Bold + Italic the content
            ChangeLinePart(contentStart, contentEnd, element =>
            {
                element.TextRunProperties.SetTypeface(new Typeface(element.TextRunProperties.Typeface.FontFamily, FontStyle.Italic, FontWeight.Bold));
            });
        }

        // Bold
        foreach (Match match in BoldPattern.Matches(lineText))
        {
            var contentStart = lineStart + match.Groups[1].Index;
            var contentEnd = contentStart + match.Groups[1].Length;

            // Dim the ** markers
            ChangeLinePart(lineStart + match.Index, contentStart, element =>
            {
                element.TextRunProperties.SetForegroundBrush(SyntaxDimBrush);
            });
            ChangeLinePart(contentEnd, lineStart + match.Index + match.Length, element =>
            {
                element.TextRunProperties.SetForegroundBrush(SyntaxDimBrush);
            });

            // Bold the content
            ChangeLinePart(contentStart, contentEnd, element =>
            {
                element.TextRunProperties.SetTypeface(new Typeface(element.TextRunProperties.Typeface.FontFamily, FontStyle.Normal, FontWeight.Bold));
            });
        }

        // Italic
        foreach (Match match in ItalicPattern.Matches(lineText))
        {
            var contentStart = lineStart + match.Groups[1].Index;
            var contentEnd = contentStart + match.Groups[1].Length;

            // Dim the * markers
            ChangeLinePart(lineStart + match.Index, contentStart, element =>
            {
                element.TextRunProperties.SetForegroundBrush(SyntaxDimBrush);
            });
            ChangeLinePart(contentEnd, lineStart + match.Index + match.Length, element =>
            {
                element.TextRunProperties.SetForegroundBrush(SyntaxDimBrush);
            });

            // Italicize the content
            ChangeLinePart(contentStart, contentEnd, element =>
            {
                element.TextRunProperties.SetTypeface(new Typeface(element.TextRunProperties.Typeface.FontFamily, FontStyle.Italic, element.TextRunProperties.Typeface.Weight));
            });
        }

        // Inline code
        foreach (Match match in InlineCodePattern.Matches(lineText))
        {
            var fullStart = lineStart + match.Index;
            var fullEnd = fullStart + match.Length;

            // Dim backticks
            ChangeLinePart(fullStart, fullStart + 1, element =>
            {
                element.TextRunProperties.SetForegroundBrush(SyntaxDimBrush);
            });
            ChangeLinePart(fullEnd - 1, fullEnd, element =>
            {
                element.TextRunProperties.SetForegroundBrush(SyntaxDimBrush);
            });

            // Style code content
            ChangeLinePart(fullStart + 1, fullEnd - 1, element =>
            {
                element.TextRunProperties.SetTypeface(new Typeface("Cascadia Mono, Menlo, DejaVu Sans Mono, Consolas, Courier New"));
                element.BackgroundBrush = CodeBgBrush;
            });
        }
    }
}
