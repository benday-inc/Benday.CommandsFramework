namespace Benday.CommandsFramework.DataFormatting;

/// <summary>
/// Rows a command produced, handed over as rows rather than as text.
/// </summary>
/// <remarks>
/// A command that writes a table with WriteLine() has told whatever is showing its output
/// nothing: line 7 is a line, not work item 1234. Written through WriteTable() the same table
/// reads identically on a console, and an interface that can do more with rows -- sort them,
/// filter them, select one -- gets the rows.
///
/// The cells are values rather than text. A column formats its value for display, and the
/// value itself is what gets sorted, because a date or a number sorted as text comes out in
/// the wrong order.
/// </remarks>
public class CommandTable
{
    private readonly List<CommandTableColumn> _Columns = new();
    private readonly List<CommandTableRow> _Rows = new();

    /// <summary>
    /// Constructor.
    /// </summary>
    public CommandTable()
        : this(string.Empty)
    {
    }

    /// <summary>
    /// Constructor.
    /// </summary>
    /// <param name="name">
    /// What the table is, for something that shows it a title or has to tell one of a
    /// command's tables from another. It is not written when the table is written as text.
    /// </param>
    public CommandTable(string name)
    {
        Name = name ?? string.Empty;
    }

    /// <summary>
    /// What the table is. Not part of the text.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// The columns, in order.
    /// </summary>
    public IReadOnlyList<CommandTableColumn> Columns => _Columns;

    /// <summary>
    /// The rows, in the order they were added.
    /// </summary>
    public IReadOnlyList<CommandTableRow> Rows => _Rows;

    /// <summary>
    /// The columns that are drawn when the table is drawn as a list.
    /// </summary>
    public IEnumerable<CommandTableColumn> VisibleColumns =>
        _Columns.Where(x => x.IsHidden == false);

    /// <summary>
    /// The column whose value identifies a row, or null when no column was marked.
    /// </summary>
    public CommandTableColumn? KeyColumn => _Columns.FirstOrDefault(x => x.IsKey == true);

    /// <summary>
    /// Adds a column whose key is its heading with the whitespace taken out.
    /// </summary>
    /// <param name="name">The heading</param>
    /// <returns>The column, for configuring</returns>
    public CommandTableColumn AddColumn(string name)
    {
        var key = CommandTableColumn.GetDefaultKey(name);

        if (key.Length == 0)
        {
            throw new ArgumentException(
                "A column with a blank heading needs a key. Use AddColumn(name, key).",
                nameof(name));
        }

        return AddColumn(name, key);
    }

    /// <summary>
    /// Adds a column.
    /// </summary>
    /// <param name="name">The heading</param>
    /// <param name="key">What refers to the column from outside the command</param>
    /// <returns>The column, for configuring</returns>
    public CommandTableColumn AddColumn(string name, string key)
    {
        if (string.IsNullOrWhiteSpace(key) == true)
        {
            throw new ArgumentException("A column key cannot be blank.", nameof(key));
        }

        if (_Rows.Count > 0)
        {
            // every row already there would be a value short
            throw new InvalidOperationException(
                "Columns cannot be added to a table that already has rows.");
        }

        if (IsKeyTakenByAnotherColumn(key, null) == true)
        {
            throw new InvalidOperationException(
                $"The table already has a column with the key '{key}'. " +
                "Give one of them a different key with AddColumn(name, key).");
        }

        var column = new CommandTableColumn(this, name ?? string.Empty, key, _Columns.Count);

        _Columns.Add(column);

        return column;
    }

    /// <summary>
    /// Adds a row.
    /// </summary>
    /// <param name="values">One value per column, in column order</param>
    /// <returns>The row</returns>
    public CommandTableRow AddRow(params object?[] values)
    {
        return AddRowForItem(null, values);
    }

    /// <summary>
    /// Adds a row and records the object it was built from.
    /// </summary>
    internal CommandTableRow AddRowForItem(object? item, object?[] values)
    {
        // 'AddRow(null)' arrives as a null array rather than as one null value
        values ??= new object?[] { null };

        if (values.Length != _Columns.Count)
        {
            throw new ArgumentException(
                $"Expected {_Columns.Count} values but received {values.Length}.",
                nameof(values));
        }

        // copied, so that a caller reusing one array for every row does not end up with
        // every row holding the last one's values
        var row = new CommandTableRow(this, (object?[])values.Clone(), item);

        _Rows.Add(row);

        return row;
    }

    /// <summary>
    /// Finds a column by its key, without regard to case.
    /// </summary>
    /// <param name="key">The key</param>
    /// <param name="column">The column, when there is one</param>
    /// <returns>True when the table has a column with that key</returns>
    public bool TryGetColumn(string key, out CommandTableColumn column)
    {
        var match = _Columns.FirstOrDefault(
            x => ArgumentCollection.ArgumentNameComparer.Equals(x.Key, key));

        column = match!;

        return match is not null;
    }

    /// <summary>
    /// Gets a column by its key, without regard to case.
    /// </summary>
    /// <param name="key">The key</param>
    public CommandTableColumn GetColumn(string key)
    {
        if (TryGetColumn(key, out var column) == false)
        {
            throw new KeyNotFoundException(
                $"The table has no column with the key '{key}'. " +
                $"It has: {string.Join(", ", _Columns.Select(x => x.Key))}.");
        }

        return column;
    }

    internal bool IsKeyTakenByAnotherColumn(string key, CommandTableColumn? except)
    {
        return _Columns.Any(x =>
            ReferenceEquals(x, except) == false &&
            ArgumentCollection.ArgumentNameComparer.Equals(x.Key, key));
    }

    /// <summary>
    /// The table as text: a line of headings and a line per row, hidden columns left out.
    /// </summary>
    /// <remarks>
    /// Laid out by TableFormatter, so that there is one text layout for a table and a
    /// command moving from one to the other writes what it wrote before.
    /// </remarks>
    public string ToText()
    {
        var columns = VisibleColumns.ToList();

        var formatter = new TableFormatter();

        if (columns.Count == 0)
        {
            return formatter.FormatTable();
        }

        var text = _Rows
            .Select(row => columns.Select(column => row.GetText(column)).ToArray())
            .ToList();

        for (var index = 0; index < columns.Count; index++)
        {
            var column = columns[index];

            if (column.Alignment != CommandTableAlignment.Right)
            {
                formatter.AddColumn(column.Name);

                continue;
            }

            // the formatter only pads on the right, so a right aligned column is padded on
            // the left to its full width before the formatter sees it
            var width = text
                .Select(x => x[index].Length)
                .Append(column.Name.Length)
                .Max();

            formatter.AddColumn(column.Name.PadLeft(width));

            foreach (var row in text)
            {
                row[index] = row[index].PadLeft(width);
            }
        }

        foreach (var row in text)
        {
            formatter.AddData(row);
        }

        return formatter.FormatTable();
    }

    /// <summary>
    /// Starts a table built from a list of objects, one row per object.
    /// </summary>
    /// <typeparam name="T">The type of the objects</typeparam>
    /// <param name="items">The objects</param>
    /// <param name="name">What the table is</param>
    /// <returns>A builder to add the columns to</returns>
    public static CommandTableBuilder<T> From<T>(IEnumerable<T> items, string name = "")
    {
        ArgumentNullException.ThrowIfNull(items);

        return new CommandTableBuilder<T>(items, name);
    }

    /// <summary>
    /// Makes a table from a TableFormatter that has already been filled in.
    /// </summary>
    /// <remarks>
    /// This is the way across for a command that already builds one. Every cell is text,
    /// because text is all a TableFormatter holds, so the columns sort as text.
    ///
    /// A TableFormatter places no rules on its headings and a CommandTable does on its keys,
    /// so keys are made up where a heading is blank or is used twice -- two columns both
    /// called 'id' in the result of a query, say. The headings are left exactly as they were.
    /// </remarks>
    /// <param name="formatter">The filled in formatter</param>
    /// <param name="name">What the table is</param>
    public static CommandTable FromTableFormatter(TableFormatter formatter, string name = "")
    {
        ArgumentNullException.ThrowIfNull(formatter);

        var table = new CommandTable(name);

        for (var index = 0; index < formatter.Columns.Count; index++)
        {
            var heading = formatter.Columns[index].Name ?? string.Empty;

            table.AddColumn(heading, table.GetUnusedKey(heading, index));
        }

        foreach (var row in formatter.Data)
        {
            table.AddRow(row.Cast<object?>().ToArray());
        }

        return table;
    }

    private string GetUnusedKey(string heading, int index)
    {
        var key = CommandTableColumn.GetDefaultKey(heading);

        if (key.Length == 0)
        {
            key = $"Column{index + 1}";
        }

        var candidate = key;
        var suffix = 2;

        while (IsKeyTakenByAnotherColumn(candidate, null) == true)
        {
            candidate = $"{key}_{suffix}";
            suffix++;
        }

        return candidate;
    }
}
