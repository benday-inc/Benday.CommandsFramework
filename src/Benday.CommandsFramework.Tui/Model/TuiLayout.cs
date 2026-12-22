namespace Benday.CommandsFramework.Tui.Model;

/// <summary>
/// How much of the terminal a list of commands is allowed to use.
/// </summary>
/// <remarks>
/// Sizing is a decision, so it lives here and gets tested, rather than being a number typed
/// into the renderer. It used to be one: the list showed twenty rows whatever the terminal
/// was, which on a tall window left most of the screen empty and made a long list feel far
/// longer than it is.
/// </remarks>
public static class TuiLayout
{
    /// <summary>
    /// Lines the prompt draws around the list: two of title, the search line, the
    /// more-choices line, and a margin so the whole thing does not sit flush against the
    /// bottom of the window.
    /// </summary>
    private const int Chrome = 6;

    /// <summary>
    /// The fewest rows worth showing. Below this a list stops being a list, and Spectre
    /// refuses a page size under three outright.
    /// </summary>
    private const int MinimumRows = 5;

    /// <summary>
    /// How many rows of a list to show in a terminal of a given height.
    /// </summary>
    /// <param name="consoleHeight">Height of the terminal, in lines</param>
    /// <returns>The page size</returns>
    public static int GetPageSize(int consoleHeight)
    {
        return Math.Max(MinimumRows, consoleHeight - Chrome);
    }

    /// <summary>
    /// Trims a description so that a row takes exactly one line.
    /// </summary>
    /// <remarks>
    /// The page size counts rows, not the lines they take, so a description long enough to
    /// wrap makes the list overflow the window it was measured against -- and the longest
    /// descriptions belong to the commands that need the most explaining, so this is the
    /// normal case rather than the odd one. A row that has to be cut says so with an ellipsis;
    /// the whole description is on the form once the command is opened.
    /// </remarks>
    /// <param name="label">The command's name, as it will be shown</param>
    /// <param name="description">What the command does</param>
    /// <param name="width">How many characters wide the terminal is</param>
    /// <returns>The description, trimmed to fit, or empty when there is no room for one</returns>
    public static string FitDescription(string label, string description, int width)
    {
        if (string.IsNullOrWhiteSpace(description) == true)
        {
            return string.Empty;
        }

        // a description written across several lines is one line here
        var text = description
            .Replace("\r\n", " ")
            .Replace('\n', ' ')
            .Replace('\r', ' ')
            .Trim();

        // what the row costs before a single character of description: four for the indent
        // drawn in front of a row inside a group, three for the ' - ', and one spare so a row
        // that fills the line exactly does not tip over onto a second one. Measured against a
        // real terminal, where five was two short and every long row still wrapped.
        const int Decoration = 8;

        var room = width - (label ?? string.Empty).Length - Decoration;

        if (room < MinimumDescription)
        {
            // no room worth having: the name on its own is more use than three letters of a
            // sentence
            return string.Empty;
        }

        if (text.Length <= room)
        {
            return text;
        }

        return string.Concat(text.Substring(0, room - 1).TrimEnd(), "…");
    }

    /// <summary>
    /// The shortest description worth showing. Less than this and the row is all ellipsis.
    /// </summary>
    private const int MinimumDescription = 12;

    /// <summary>
    /// The narrowest a column is squeezed to. Below this a cell is all ellipsis.
    /// </summary>
    public const int MinimumColumnWidth = 8;

    /// <summary>
    /// How many rows of a table to write into the transcript of a run before saying how many
    /// more there are.
    /// </summary>
    /// <param name="consoleHeight">Height of the terminal, in lines</param>
    public static int GetInlineTableRows(int consoleHeight)
    {
        return GetPageSize(consoleHeight);
    }

    /// <summary>
    /// Decides how wide each column of a table is drawn in a pane of a given width.
    /// </summary>
    /// <remarks>
    /// A table that fits is drawn as it is. One that does not has its widest column
    /// squeezed first, because the widest column is the one with a sentence in it and a
    /// sentence survives being cut where an id does not. When squeezing is not enough the
    /// last column is left out and the rest get their room back -- a column that is left out
    /// is still on the row, and is shown when the row is looked at on its own.
    /// </remarks>
    /// <param name="naturalWidths">The width each column would like</param>
    /// <param name="width">The room there is</param>
    /// <param name="keepIndex">A column that is never squeezed, such as the one that
    /// identifies the row</param>
    /// <returns>A width per column, zero for one that is left out</returns>
    public static int[] FitColumns(
        IReadOnlyList<int> naturalWidths, int width, int? keepIndex = null)
    {
        ArgumentNullException.ThrowIfNull(naturalWidths);

        var widths = new int[naturalWidths.Count];

        for (var count = naturalWidths.Count; count > 0; count--)
        {
            for (var index = 0; index < widths.Length; index++)
            {
                widths[index] = index < count ? Math.Max(naturalWidths[index], 1) : 0;
            }

            if (TrySqueeze(widths, count, width, keepIndex) == true)
            {
                return widths;
            }
        }

        // not even one column fits at its smallest, so the first gets whatever there is
        if (widths.Length > 0)
        {
            widths[0] = Math.Max(width, 1);
        }

        return widths;
    }

    /// <summary>
    /// Takes width from the widest columns until the first 'count' of them fit.
    /// </summary>
    private static bool TrySqueeze(int[] widths, int count, int width, int? keepIndex)
    {
        while (true)
        {
            // one space between columns
            var excess = widths.Take(count).Sum() + (count - 1) - width;

            if (excess <= 0)
            {
                return true;
            }

            var widest = -1;

            for (var index = 0; index < count; index++)
            {
                if (index == keepIndex || widths[index] <= MinimumColumnWidth)
                {
                    continue;
                }

                if (widest < 0 || widths[index] > widths[widest])
                {
                    widest = index;
                }
            }

            if (widest < 0)
            {
                return false;
            }

            widths[widest] = Math.Max(MinimumColumnWidth, widths[widest] - excess);
        }
    }

    /// <summary>
    /// Makes a cell's text exactly as wide as its column.
    /// </summary>
    /// <param name="text">The text</param>
    /// <param name="width">The width of the column</param>
    /// <param name="alignRight">Whether the text sits against the right edge</param>
    public static string FitCell(string? text, int width, bool alignRight = false)
    {
        if (width <= 0)
        {
            return string.Empty;
        }

        var value = ToSingleLine(text);

        if (value.Length > width)
        {
            return width == 1 ? "…" : string.Concat(value.Substring(0, width - 1), "…");
        }

        return alignRight == true ? value.PadLeft(width) : value.PadRight(width);
    }

    /// <summary>
    /// Text with its line endings and tabs turned into spaces, so that it takes one line.
    /// </summary>
    public static string ToSingleLine(string? text)
    {
        return (text ?? string.Empty)
            .Replace("\r\n", " ")
            .Replace('\n', ' ')
            .Replace('\r', ' ')
            .Replace('\t', ' ');
    }
}
