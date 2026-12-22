namespace Benday.CommandsFramework.DataFormatting;

/// <summary>
/// Builds a <see cref="CommandTable"/> from a list of objects, one row per object.
/// </summary>
/// <remarks>
/// For the command that has a list and writes a line per item:
/// <code>
/// WriteTable(CommandTable.From(repos, "Repositories")
///     .Column("Name", x => x.Name)
///     .Column("Id", x => x.Id).AsKey()
///     .Column("Url", x => x.WebUrl).AsLink());
/// </code>
/// AsKey(), AsLink() and the rest apply to the column added just before them.
/// </remarks>
/// <typeparam name="T">The type of the objects</typeparam>
public sealed class CommandTableBuilder<T>
{
    private readonly List<T> _Items;
    private readonly CommandTable _Table;
    private readonly List<Func<T, object?>> _Selectors = new();
    private CommandTable? _Built;

    internal CommandTableBuilder(IEnumerable<T> items, string name)
    {
        // read once, here, so that a query handed in as the list runs once rather than once
        // per time the table is asked for
        _Items = items.ToList();
        _Table = new CommandTable(name);
    }

    /// <summary>
    /// Adds a column.
    /// </summary>
    /// <param name="name">The heading</param>
    /// <param name="value">Gets the column's value from an object</param>
    public CommandTableBuilder<T> Column(string name, Func<T, object?> value)
    {
        ArgumentNullException.ThrowIfNull(value);
        AssertNotBuilt();

        _Table.AddColumn(name);
        _Selectors.Add(value);

        return this;
    }

    /// <summary>
    /// Adds a column with a key of its own.
    /// </summary>
    /// <param name="name">The heading</param>
    /// <param name="key">What refers to the column from outside the command</param>
    /// <param name="value">Gets the column's value from an object</param>
    public CommandTableBuilder<T> Column(string name, string key, Func<T, object?> value)
    {
        ArgumentNullException.ThrowIfNull(value);
        AssertNotBuilt();

        _Table.AddColumn(name, key);
        _Selectors.Add(value);

        return this;
    }

    /// <summary>
    /// Says that the value in the last column added identifies the row.
    /// </summary>
    public CommandTableBuilder<T> AsKey() => Configure(x => x.AsKey());

    /// <summary>
    /// Says that the value in the last column added is an address that can be opened.
    /// </summary>
    public CommandTableBuilder<T> AsLink() => Configure(x => x.AsLink());

    /// <summary>
    /// Carries the last column added with the row without drawing it in the list.
    /// </summary>
    public CommandTableBuilder<T> Hidden() => Configure(x => x.Hidden());

    /// <summary>
    /// Puts the text of the last column added against the right edge of the column.
    /// </summary>
    public CommandTableBuilder<T> AlignRight() => Configure(x => x.AlignRight());

    /// <summary>
    /// Sets the format string for the last column added.
    /// </summary>
    /// <param name="format">A format string, such as "yyyy-MM-dd" or "N0"</param>
    public CommandTableBuilder<T> WithFormat(string format) =>
        Configure(x => x.WithFormat(format));

    /// <summary>
    /// Builds the table. Asking again returns the same table.
    /// </summary>
    public CommandTable Build()
    {
        if (_Built is not null)
        {
            return _Built;
        }

        foreach (var item in _Items)
        {
            var values = new object?[_Selectors.Count];

            for (var index = 0; index < values.Length; index++)
            {
                values[index] = _Selectors[index](item);
            }

            _Table.AddRowForItem(item, values);
        }

        _Built = _Table;

        return _Built;
    }

    /// <summary>
    /// Lets a builder be handed to anything that takes a table.
    /// </summary>
    /// <param name="builder">The builder</param>
    public static implicit operator CommandTable(CommandTableBuilder<T> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        return builder.Build();
    }

    private CommandTableBuilder<T> Configure(Action<CommandTableColumn> configure)
    {
        AssertNotBuilt();

        if (_Table.Columns.Count == 0)
        {
            throw new InvalidOperationException(
                "There is no column to configure yet. Add one with Column() first.");
        }

        configure(_Table.Columns[_Table.Columns.Count - 1]);

        return this;
    }

    private void AssertNotBuilt()
    {
        if (_Built is not null)
        {
            throw new InvalidOperationException(
                "The table has already been built and cannot be changed through the builder.");
        }
    }
}
