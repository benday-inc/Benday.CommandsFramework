using Benday.CommandsFramework.DataFormatting;
using Benday.CommandsFramework.Tui.Model;

using Spectre.Console;

namespace Benday.CommandsFramework.Tui.Screens;

/// <summary>
/// Shows a table a command produced as something to look through: move, sort, filter, look
/// at one row, copy it, open its link.
/// </summary>
/// <remarks>
/// This is the one screen that takes the whole terminal and reads keys itself, because a
/// list prompt cannot draw columns or take a sort key. It runs in the terminal's alternate
/// screen, so leaving it puts the transcript back exactly as it was.
///
/// Which rows show, in what order, and which is selected are all decided by TuiResultTable.
/// What is here is the mapping from a key to one of its methods, and the drawing.
/// </remarks>
internal sealed class ResultTableScreen
{
    private enum Mode
    {
        List,
        Detail,
        Actions,
        Help
    }

    private enum LineStyle
    {
        Normal,
        Title,
        Heading,
        Selected,
        Dim,
        Message
    }

    private readonly IAnsiConsole _Console;
    private readonly TuiResultTable _Table;
    private readonly Func<string, bool> _Copy;
    private readonly Func<string, bool> _Open;
    private readonly int[] _NaturalWidths;
    private readonly bool _CanRefresh;

    private ResultTableOutcome? _Outcome;
    private int _ActionIndex;

    private Mode _Mode = Mode.List;
    private bool _IsEditingFilter;
    private string _Message = string.Empty;
    private int _DrawnWidth;
    private int _DrawnHeight;

    /// <summary>
    /// Constructor.
    /// </summary>
    /// <param name="console">Where to draw</param>
    /// <param name="table">What to show</param>
    /// <param name="copy">Puts text on the clipboard, or null for the system clipboard</param>
    /// <param name="open">Opens an address, or null for the system browser</param>
    /// <param name="canRefresh">Whether whoever opened this can fetch the table again</param>
    public ResultTableScreen(
        IAnsiConsole console,
        TuiResultTable table,
        Func<string, bool>? copy = null,
        Func<string, bool>? open = null,
        bool canRefresh = false)
    {
        _Console = console;
        _Table = table;
        _CanRefresh = canRefresh;
        _Copy = copy ?? Clipboard.TryCopy;
        _Open = open ?? BrowserLauncher.TryOpen;

        // measured once, over every row, so that the columns do not change width as the
        // list is scrolled or filtered
        _NaturalWidths = table.Columns
            .Select(column => table.Table.Rows
                .Select(row => TuiLayout.ToSingleLine(row.GetText(column)).Length)
                .Append(column.Name.Length)
                .Max())
            .ToArray();
    }

    /// <summary>
    /// What was last drawn, a line at a time, as plain text.
    /// </summary>
    internal IReadOnlyList<string> LastFrame { get; private set; } = [];

    /// <summary>
    /// After a run that wrote tables: offers to look through them, and comes back here each
    /// time one is closed.
    /// </summary>
    /// <param name="console">Where to draw</param>
    /// <param name="tables">The tables the run wrote</param>
    /// <param name="cancellationToken">Closes the interface</param>
    public static void Offer(
        IAnsiConsole console,
        IReadOnlyList<CommandTable> tables,
        CancellationToken cancellationToken)
    {
        while (true)
        {
            var table = AskToBrowse(console, tables, cancellationToken);

            if (table is null)
            {
                return;
            }

            new ResultTableScreen(console, new TuiResultTable(table)).Show(cancellationToken);
        }
    }

    /// <summary>
    /// Asks whether to look through the tables a run wrote, and which one.
    /// </summary>
    /// <returns>The table to show, or null to go back</returns>
    public static CommandTable? AskToBrowse(
        IAnsiConsole console,
        IReadOnlyList<CommandTable> tables,
        CancellationToken cancellationToken)
    {
        if (tables.Count == 0 || console.Profile.Capabilities.Interactive == false)
        {
            return null;
        }

        var what = tables.Count == 1
            ? Describe(tables[0])
            : $"{tables.Count} tables";

        while (cancellationToken.IsCancellationRequested == false)
        {
            console.MarkupLine(
                $"[grey]Press enter to look through {Markup.Escape(what)}, " +
                "or esc to go back to the form.[/]");

            var key = ReadKey(console, cancellationToken);

            if (key is null || key.Value.Key == ConsoleKey.Escape)
            {
                return null;
            }

            if (key.Value.Key == ConsoleKey.Enter)
            {
                return tables.Count == 1 ? tables[0] : Choose(console, tables);
            }
        }

        return null;
    }

    /// <summary>
    /// Waits for enter, under a line saying where it goes.
    /// </summary>
    public static void WaitForEnter(
        IAnsiConsole console, string message, CancellationToken cancellationToken)
    {
        if (console.Profile.Capabilities.Interactive == false)
        {
            return;
        }

        console.MarkupLine($"[grey]{Markup.Escape(message)}[/]");

        while (cancellationToken.IsCancellationRequested == false)
        {
            var key = ReadKey(console, cancellationToken);

            if (key is null ||
                key.Value.Key == ConsoleKey.Enter ||
                key.Value.Key == ConsoleKey.Escape)
            {
                return;
            }
        }
    }

    private static CommandTable Choose(IAnsiConsole console, IReadOnlyList<CommandTable> tables)
    {
        var prompt = new SelectionPrompt<int>()
            .Title("Which table?")
            .UseConverter(index => Markup.Escape(Describe(tables[index])));

        prompt.AddChoices(Enumerable.Range(0, tables.Count));

        return tables[console.Prompt(prompt)];
    }

    private static string Describe(CommandTable table)
    {
        var rows = table.Rows.Count == 1 ? "1 row" : $"{table.Rows.Count} rows";

        return string.IsNullOrWhiteSpace(table.Name) == true
            ? $"the {rows}"
            : $"{table.Name} ({rows})";
    }

    /// <summary>
    /// Shows the table until it is closed, or until something is asked for that this screen
    /// cannot do itself: running a command on a row, or fetching the table again.
    /// </summary>
    /// <remarks>
    /// Running a command writes a transcript, and that belongs on the ordinary screen where
    /// it can be scrolled back through, not in here. So this leaves, says what was asked
    /// for, and is shown again afterwards with everything where it was.
    /// </remarks>
    /// <param name="cancellationToken">Closes the interface</param>
    /// <returns>Why it was left</returns>
    public ResultTableOutcome Show(CancellationToken cancellationToken)
    {
        _Outcome = null;
        _DrawnWidth = 0;
        _DrawnHeight = 0;

        if (_Console.Profile.Capabilities.Interactive == false)
        {
            // nothing is going to press a key
            return ResultTableOutcome.Closed;
        }

        using var closing = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        // ctrl-c closes this screen rather than the process. Left alone it would end the
        // process from inside the alternate screen, and the terminal would stay there.
        ConsoleCancelEventHandler onInterrupt = (_, e) =>
        {
            e.Cancel = true;
            closing.Cancel();
        };

        var hooked = TryHook(onInterrupt);

        try
        {
            var capabilities = _Console.Profile.Capabilities;

            if (capabilities.Ansi == true && capabilities.AlternateBuffer == true)
            {
                _Console.AlternateScreen(() => Loop(closing.Token));
            }
            else
            {
                Loop(closing.Token);
            }
        }
        finally
        {
            if (hooked == true)
            {
                System.Console.CancelKeyPress -= onInterrupt;
            }
        }

        return _Outcome ?? ResultTableOutcome.Closed;
    }

    private static bool TryHook(ConsoleCancelEventHandler handler)
    {
        try
        {
            System.Console.CancelKeyPress += handler;

            return true;
        }
        catch (Exception)
        {
            // a process with no console to press it in
            return false;
        }
    }

    private void Loop(CancellationToken cancellationToken)
    {
        _Console.Cursor.Hide();

        try
        {
            while (cancellationToken.IsCancellationRequested == false)
            {
                Draw();

                var key = ReadKey(_Console, cancellationToken);

                if (key is null || HandleKey(key.Value) == false)
                {
                    return;
                }
            }
        }
        finally
        {
            _Console.Cursor.Show();
        }
    }

    private static ConsoleKeyInfo? ReadKey(IAnsiConsole console, CancellationToken cancellationToken)
    {
        try
        {
            return console.Input.ReadKeyAsync(true, cancellationToken)
                .GetAwaiter()
                .GetResult();
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (InvalidOperationException)
        {
            // there is no keyboard to read: input is redirected, or has run out. That is
            // the end of anything this screen can be asked to do.
            return null;
        }
    }

    /// <summary>
    /// How many rows of the table fit: the window less the title, the summary, the
    /// headings, the message line and the keys.
    /// </summary>
    private int BodyHeight => Math.Max(_Console.Profile.Height - 5, 1);

    /// <summary>
    /// Does what a key asks.
    /// </summary>
    /// <returns>False when the key closes the screen</returns>
    internal bool HandleKey(ConsoleKeyInfo key)
    {
        _Message = string.Empty;

        if (_IsEditingFilter == true)
        {
            EditFilter(key);

            return true;
        }

        if (_Mode == Mode.Help)
        {
            _Mode = Mode.List;

            return true;
        }

        if (_Mode == Mode.Actions)
        {
            return HandleActionsKey(key);
        }

        switch (key.Key)
        {
            case ConsoleKey.UpArrow:
                _Table.Move(-1);
                return true;

            case ConsoleKey.DownArrow:
                _Table.Move(1);
                return true;

            case ConsoleKey.PageUp:
                _Table.Move(-BodyHeight);
                return true;

            case ConsoleKey.PageDown:
                _Table.Move(BodyHeight);
                return true;

            case ConsoleKey.Home:
                _Table.MoveToFirst();
                return true;

            case ConsoleKey.End:
                _Table.MoveToLast();
                return true;

            case ConsoleKey.Enter:
                return RunDefaultActionOrShowDetail(openFormFirst: false);

            case ConsoleKey.Escape:
                return GoBack();
        }

        switch (key.KeyChar)
        {
            case 'd':
                ToggleDetail();
                break;

            case 'q':
                return GoBack();

            case 'a':
                ShowActions();
                break;

            case 'e' when _Table.GetDefaultAction() is not null:
                return RunDefaultActionOrShowDetail(openFormFirst: true);

            case 'r' when _CanRefresh == true:
                return Leave(ResultTableOutcome.Refresh);

            case '/' when _Mode == Mode.List:
                // starts from the filter there is, so it can be added to
                _FilterText = _Table.Filter;
                _IsEditingFilter = true;
                break;

            case 's' when _Mode == Mode.List:
                _Table.SortByNextColumn();
                break;

            case 'S' when _Mode == Mode.List:
                _Table.ReverseSort();
                break;

            case 'c':
                Copy(_Table.GetSelectedKeyText(), "Copied");
                break;

            case 'C':
                Copy(_Table.GetSelectedRowText(), "Copied the row");
                break;

            case 'o':
                Open();
                break;

            case '?':
                _Mode = Mode.Help;
                break;
        }

        return true;
    }

    /// <summary>
    /// Leaves the screen with something for whoever opened it to do.
    /// </summary>
    private bool Leave(ResultTableOutcome outcome)
    {
        _Outcome = outcome;
        _Mode = Mode.List;

        return false;
    }

    /// <summary>
    /// What enter does: runs the row's first action when it has one, and otherwise shows
    /// the row, which is all there is to do with it.
    /// </summary>
    private bool RunDefaultActionOrShowDetail(bool openFormFirst)
    {
        var action = _Table.GetDefaultAction();

        if (action is null)
        {
            ToggleDetail();

            return true;
        }

        return Leave(ResultTableOutcome.Run(action, openFormFirst));
    }

    private void ShowActions()
    {
        if (_Table.SelectedRow is null)
        {
            return;
        }

        if (_Table.GetSelectedActions().Count == 0)
        {
            _Message = _Table.HasActions == true
                ? "There is nothing to run on this row."
                : "There is nothing to run on these rows.";

            return;
        }

        _ActionIndex = 0;
        _Mode = Mode.Actions;
    }

    /// <summary>
    /// Takes a key while the list of what can be done with the row is showing.
    /// </summary>
    private bool HandleActionsKey(ConsoleKeyInfo key)
    {
        var actions = _Table.GetSelectedActions();

        _ActionIndex = Math.Min(Math.Max(_ActionIndex, 0), Math.Max(actions.Count - 1, 0));

        switch (key.Key)
        {
            case ConsoleKey.UpArrow:
                _ActionIndex = Math.Max(_ActionIndex - 1, 0);
                return true;

            case ConsoleKey.DownArrow:
                _ActionIndex = Math.Min(_ActionIndex + 1, Math.Max(actions.Count - 1, 0));
                return true;

            case ConsoleKey.Escape:
                _Mode = Mode.List;
                return true;

            case ConsoleKey.Enter:
                return RunSelectedAction(actions, openFormFirst: false);
        }

        switch (key.KeyChar)
        {
            case 'e':
                return RunSelectedAction(actions, openFormFirst: true);

            case 'q':
            case 'a':
                _Mode = Mode.List;
                break;
        }

        return true;
    }

    private bool RunSelectedAction(IReadOnlyList<TuiRowAction> actions, bool openFormFirst)
    {
        if (actions.Count == 0)
        {
            _Mode = Mode.List;

            return true;
        }

        var action = actions[_ActionIndex];

        if (action.IsAvailable == false)
        {
            _Message = action.UnavailableReason;

            return true;
        }

        return Leave(ResultTableOutcome.Run(action, openFormFirst));
    }

    /// <summary>
    /// Steps back one level: out of the detail, then out of a filter, then out of the screen.
    /// </summary>
    private bool GoBack()
    {
        if (_Mode == Mode.Detail)
        {
            _Mode = Mode.List;

            return true;
        }

        if (_Table.HasFilter == true)
        {
            _Table.SetFilter(string.Empty);

            return true;
        }

        return false;
    }

    private void ToggleDetail()
    {
        if (_Mode == Mode.Detail)
        {
            _Mode = Mode.List;
        }
        else if (_Table.SelectedRow is not null)
        {
            _Mode = Mode.Detail;
        }
    }

    /// <summary>
    /// Takes a key while the filter is being typed. The rows narrow with each one.
    /// </summary>
    private void EditFilter(ConsoleKeyInfo key)
    {
        switch (key.Key)
        {
            case ConsoleKey.Enter:
                _IsEditingFilter = false;
                return;

            case ConsoleKey.Escape:
                _IsEditingFilter = false;
                _Table.SetFilter(string.Empty);
                return;

            case ConsoleKey.Backspace:
                _FilterText = _FilterText.Length == 0
                    ? string.Empty
                    : _FilterText.Substring(0, _FilterText.Length - 1);
                break;

            default:
                if (char.IsControl(key.KeyChar) == true)
                {
                    return;
                }

                _FilterText += key.KeyChar;
                break;
        }

        _Table.SetFilter(_FilterText);
    }

    /// <summary>
    /// The filter as typed. Kept apart from the table's, which is trimmed, so that a space
    /// between two words can be typed at all.
    /// </summary>
    private string _FilterText = string.Empty;

    private void Copy(string? text, string done)
    {
        if (text is null)
        {
            return;
        }

        _Message = _Copy(text) == true
            ? $"{done}: {TuiLayout.ToSingleLine(text)}"
            : "There is no clipboard tool here.";
    }

    private void Open()
    {
        if (_Table.LinkColumn is null)
        {
            _Message = "These rows have no link to open.";

            return;
        }

        var address = _Table.GetSelectedLink();

        if (address is null)
        {
            _Message = "This row has no web address to open.";

            return;
        }

        _Message = _Open(address) == true
            ? $"Opened {address}"
            : $"Could not open {address}";
    }

    /// <summary>
    /// Draws the screen: exactly as many lines as the window has, each exactly as wide as
    /// the window, so that what was there before is written over rather than cleared and
    /// redrawn.
    /// </summary>
    private void Draw()
    {
        // one short of the width, because a character in the last column moves some
        // terminals onto the next line
        var width = Math.Max(_Console.Profile.Width - 1, 10);
        var height = Math.Max(_Console.Profile.Height, 6);

        var lines = _Mode switch
        {
            Mode.Detail => GetDetailLines(width, height),
            Mode.Actions => GetActionLines(),
            Mode.Help => GetHelpLines(),
            _ => GetListLines(width, height)
        };

        // the body is padded so the message and the keys are always the last two lines
        while (lines.Count < height - 2)
        {
            lines.Add((string.Empty, LineStyle.Normal));
        }

        lines.RemoveRange(height - 2, lines.Count - (height - 2));
        lines.Add((_Message, LineStyle.Message));
        lines.Add((GetKeys(width), LineStyle.Dim));

        var frame = lines
            .Select(x => (Text: TuiLayout.FitCell(x.Item1, width), Style: x.Item2))
            .ToList();

        LastFrame = frame.Select(x => x.Text.TrimEnd()).ToList();

        if (width != _DrawnWidth || height != _DrawnHeight)
        {
            // the window is a different size from last time, so what is on it is not where
            // this is about to write
            _Console.Clear(true);

            _DrawnWidth = width;
            _DrawnHeight = height;
        }

        _Console.Cursor.SetPosition(0, 0);

        for (var index = 0; index < frame.Count; index++)
        {
            _Console.Write(new Text(frame[index].Text, GetStyle(frame[index].Style)));

            if (index < frame.Count - 1)
            {
                _Console.WriteLine();
            }
        }
    }

    private static Style GetStyle(LineStyle style)
    {
        return style switch
        {
            LineStyle.Title => new Style(decoration: Decoration.Bold),
            LineStyle.Heading => new Style(decoration: Decoration.Underline),
            LineStyle.Selected => new Style(decoration: Decoration.Invert),
            LineStyle.Dim => new Style(foreground: Color.Grey),
            LineStyle.Message => new Style(foreground: Color.Yellow),
            _ => Style.Plain
        };
    }

    private List<(string, LineStyle)> GetListLines(int width, int height)
    {
        var lines = new List<(string, LineStyle)>
        {
            (_Table.Title, LineStyle.Title),
            (_Table.GetSummary(), LineStyle.Dim)
        };

        var columns = _Table.Columns;
        var keyColumn = _Table.Table.KeyColumn;

        int? keep = null;

        for (var index = 0; index < columns.Count; index++)
        {
            if (ReferenceEquals(columns[index], keyColumn) == true)
            {
                keep = index;
            }
        }

        // two characters in front of each row say which one is selected
        var widths = TuiLayout.FitColumns(_NaturalWidths, width - 2, keep);

        lines.Add(("  " + GetRowText(widths, index => columns[index].Name), LineStyle.Heading));

        var rows = _Table.GetVisibleRows(height - 5);

        if (rows.Count == 0)
        {
            lines.Add((
                _Table.HasFilter == true
                    ? "  No rows match. Press esc to clear the filter."
                    : "  There are no rows.",
                LineStyle.Dim));
        }

        foreach (var row in rows)
        {
            var selected = ReferenceEquals(row, _Table.SelectedRow);

            lines.Add((
                (selected == true ? "> " : "  ") +
                    GetRowText(widths, index => row.GetText(columns[index])),
                selected == true ? LineStyle.Selected : LineStyle.Normal));
        }

        return lines;
    }

    private string GetRowText(int[] widths, Func<int, string> getText)
    {
        var cells = new List<string>();

        for (var index = 0; index < widths.Length; index++)
        {
            if (widths[index] == 0)
            {
                continue;
            }

            cells.Add(TuiLayout.FitCell(
                getText(index),
                widths[index],
                _Table.Columns[index].Alignment == CommandTableAlignment.Right));
        }

        return string.Join(" ", cells);
    }

    /// <summary>
    /// One row with every column on a line of its own, hidden ones included, and nothing
    /// cut short: this is where a value too long for the list can be read.
    /// </summary>
    private List<(string, LineStyle)> GetDetailLines(int width, int height)
    {
        var lines = new List<(string, LineStyle)>
        {
            (_Table.Title, LineStyle.Title),
            ($"Row {_Table.SelectedIndex + 1} of {_Table.Rows.Count}", LineStyle.Dim),
            (string.Empty, LineStyle.Normal)
        };

        var detail = _Table.GetSelectedDetail();
        var labelWidth = detail.Count == 0 ? 0 : detail.Max(x => x.Key.Length);
        var room = Math.Max(width - labelWidth - 2, 10);

        foreach (var item in detail)
        {
            var first = true;

            foreach (var piece in Wrap(item.Value, room))
            {
                var label = first == true
                    ? (item.Key + ":").PadRight(labelWidth + 2)
                    : new string(' ', labelWidth + 2);

                lines.Add((label + piece, LineStyle.Normal));

                first = false;
            }
        }

        var available = height - 2;

        if (lines.Count > available)
        {
            lines.RemoveRange(available - 1, lines.Count - (available - 1));
            lines.Add(("… there is more than fits in this window.", LineStyle.Dim));
        }

        return lines;
    }

    /// <summary>
    /// Breaks text into pieces no wider than the room there is, keeping its own line breaks.
    /// </summary>
    private static IEnumerable<string> Wrap(string text, int room)
    {
        var any = false;

        foreach (var line in (text ?? string.Empty).Replace("\r\n", "\n").Split('\n'))
        {
            var rest = line.Replace('\t', ' ');

            do
            {
                var take = Math.Min(room, rest.Length);

                yield return rest.Substring(0, take);

                any = true;
                rest = rest.Substring(take);
            }
            while (rest.Length > 0);
        }

        if (any == false)
        {
            yield return string.Empty;
        }
    }

    /// <summary>
    /// What can be done with the selected row, one to a line. One that cannot be run is
    /// listed with the reason, because it is a mistake in the tool and should be seen.
    /// </summary>
    private List<(string, LineStyle)> GetActionLines()
    {
        var row = _Table.SelectedRow;
        var key = row?.KeyText;

        var lines = new List<(string, LineStyle)>
        {
            (_Table.Title, LineStyle.Title),
            (key is null
                ? $"Row {_Table.SelectedIndex + 1} of {_Table.Rows.Count}"
                : $"Row {_Table.SelectedIndex + 1} of {_Table.Rows.Count}: {TuiLayout.ToSingleLine(key)}",
                LineStyle.Dim),
            (string.Empty, LineStyle.Normal)
        };

        var actions = _Table.GetSelectedActions();

        for (var index = 0; index < actions.Count; index++)
        {
            var action = actions[index];
            var selected = index == _ActionIndex;

            var text = action.IsAvailable == true
                ? $"{action.Name}  ({action.Command!.PathAsString})"
                : $"{action.Name}  (cannot be run: {action.UnavailableReason})";

            lines.Add((
                (selected == true ? "> " : "  ") + text,
                selected == true
                    ? LineStyle.Selected
                    : action.IsAvailable == true ? LineStyle.Normal : LineStyle.Dim));
        }

        return lines;
    }

    /// <summary>
    /// The keys, leaving out the ones that do nothing for this table so that the list fits
    /// in a short window.
    /// </summary>
    private List<(string, LineStyle)> GetHelpLines()
    {
        var keys = new List<(string Key, string Does)>
        {
            ("arrows, page, home/end", "move"),
            ("d", "show every column of the row, and back again")
        };

        if (_Table.HasActions == true)
        {
            keys.Add(("enter", "run the row's first action"));
            keys.Add(("a", "choose from everything that can be run on the row"));
            keys.Add(("e", "the first action, stopping at its form before it runs"));
        }
        else
        {
            keys.Add(("enter", "show every column of the row"));
        }

        if (_CanRefresh == true)
        {
            keys.Add(("r", "run the command again and show what it writes now"));
        }

        keys.Add(("/", "filter: rows that contain every word typed"));
        keys.Add(("s, S", "sort by the next column; S turns it the other way up"));
        keys.Add(("c, C", "copy what identifies the row; C copies all of it"));

        if (_Table.LinkColumn is not null)
        {
            keys.Add(("o", "open the row's link in the browser"));
        }

        keys.Add(("esc or q", "back: out of the detail, then the filter, then this screen"));

        var lines = new List<(string, LineStyle)> { ("Keys", LineStyle.Title) };

        lines.AddRange(keys.Select(x => ($"  {x.Key,-24}{x.Does}", LineStyle.Normal)));

        return lines;
    }

    /// <summary>
    /// The bottom line: the keys that do something right now.
    /// </summary>
    /// <remarks>
    /// In a narrow window the line is shortened by leaving hints out from the end, never by
    /// cutting it off: how to get help and how to get out are the two that have to be there.
    /// </remarks>
    private string GetKeys(int width)
    {
        if (_IsEditingFilter == true)
        {
            return $"Filter: {_FilterText}_   enter keeps it, esc clears it";
        }

        if (_Mode == Mode.Help)
        {
            return "Press any key to go back.";
        }

        if (_Mode == Mode.Actions)
        {
            return "up/down choose  enter run  e its form first  esc back";
        }

        var action = _Table.GetDefaultAction();

        // what enter does comes first after moving, because it is the thing most likely
        // to be wanted and the first to be believed
        var enter = action is null ? "enter detail" : $"enter {action.Name.ToLowerInvariant()}";

        var hints = _Mode == Mode.Detail
            ? new List<string> { "up/down other rows" }
            : new List<string> { "up/down move", enter, "/ filter", "s sort" };

        if (_Mode == Mode.Detail && action is not null)
        {
            hints.Add(enter);
        }

        if (_Table.HasActions == true)
        {
            hints.Add("a actions");
        }

        if (_Mode != Mode.Detail && action is not null)
        {
            hints.Add("d detail");
        }

        if (_Mode != Mode.Detail && _CanRefresh == true)
        {
            hints.Add("r refresh");
        }

        hints.Add("c copy");

        if (_Table.LinkColumn is not null)
        {
            hints.Add("o open");
        }

        var always = _Mode == Mode.Detail ? "esc back to the list" : "? keys  esc back";

        while (hints.Count > 0 && Join(hints, always).Length > width)
        {
            hints.RemoveAt(hints.Count - 1);
        }

        return Join(hints, always);
    }

    private static string Join(List<string> hints, string always)
    {
        return string.Join("  ", hints.Append(always));
    }
}

/// <summary>
/// Why the screen showing a table was left.
/// </summary>
internal sealed class ResultTableOutcome
{
    private ResultTableOutcome(bool isRefresh, TuiRowAction? action, bool openFormFirst)
    {
        IsRefresh = isRefresh;
        Action = action;
        OpenFormFirst = openFormFirst;
    }

    /// <summary>
    /// It was closed, and there is nothing to do.
    /// </summary>
    public static ResultTableOutcome Closed { get; } = new(false, null, false);

    /// <summary>
    /// The table is to be fetched again.
    /// </summary>
    public static ResultTableOutcome Refresh { get; } = new(true, null, false);

    /// <summary>
    /// A command is to be run on a row.
    /// </summary>
    public static ResultTableOutcome Run(TuiRowAction action, bool openFormFirst) =>
        new(false, action, openFormFirst);

    public bool IsClosed => IsRefresh == false && Action is null;

    public bool IsRefresh { get; }

    /// <summary>
    /// What to run, or null.
    /// </summary>
    public TuiRowAction? Action { get; }

    /// <summary>
    /// Whether to stop at the command's form even when it could be run as it is.
    /// </summary>
    public bool OpenFormFirst { get; }
}
