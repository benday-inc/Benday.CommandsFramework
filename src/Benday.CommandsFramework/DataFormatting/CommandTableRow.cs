namespace Benday.CommandsFramework.DataFormatting;

/// <summary>
/// One row of a <see cref="CommandTable"/>.
/// </summary>
public sealed class CommandTableRow
{
    private readonly CommandTable _Table;
    private readonly object?[] _Values;

    internal CommandTableRow(CommandTable table, object?[] values, object? item)
    {
        _Table = table;
        _Values = values;
        Item = item;
    }

    /// <summary>
    /// The values, one per column, in column order. These are the values the command
    /// supplied, not the text shown for them.
    /// </summary>
    public IReadOnlyList<object?> Values => _Values;

    /// <summary>
    /// The object this row was built from, when the table was built from a list of objects.
    /// Null otherwise.
    /// </summary>
    public object? Item { get; }

    /// <summary>
    /// The value in a column.
    /// </summary>
    /// <param name="column">The column</param>
    public object? GetValue(CommandTableColumn column)
    {
        ArgumentNullException.ThrowIfNull(column);

        return _Values[column.Index];
    }

    /// <summary>
    /// The value in the column with a key.
    /// </summary>
    /// <param name="key">The column's key</param>
    public object? GetValue(string key) => GetValue(_Table.GetColumn(key));

    /// <summary>
    /// The text shown for the value in a column.
    /// </summary>
    /// <param name="column">The column</param>
    public string GetText(CommandTableColumn column)
    {
        ArgumentNullException.ThrowIfNull(column);

        return column.GetText(_Values[column.Index]);
    }

    /// <summary>
    /// The text shown for the value in the column with a key.
    /// </summary>
    /// <param name="key">The column's key</param>
    public string GetText(string key) => GetText(_Table.GetColumn(key));

    /// <summary>
    /// The text that identifies this row, or null when the table has no key column.
    /// </summary>
    public string? KeyText
    {
        get
        {
            var column = _Table.KeyColumn;

            return column is null ? null : GetText(column);
        }
    }
}
