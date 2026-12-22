using System.Globalization;

namespace Benday.CommandsFramework.DataFormatting;

/// <summary>
/// How a column's text sits within the width of the column.
/// </summary>
public enum CommandTableAlignment
{
    /// <summary>
    /// Against the left edge, which is where text reads from.
    /// </summary>
    Left,

    /// <summary>
    /// Against the right edge, which is what lines up the digits of a column of numbers.
    /// </summary>
    Right
}

/// <summary>
/// One column of a <see cref="CommandTable"/>.
/// </summary>
/// <remarks>
/// A column has two names because they change for different reasons. <see cref="Name"/> is
/// the heading a person reads, and it gets reworded for cosmetic reasons. <see cref="Key"/>
/// is what something outside the command uses to refer to the column, and it should not
/// break when the heading is reworded.
/// </remarks>
public sealed class CommandTableColumn
{
    private readonly CommandTable _Table;

    internal CommandTableColumn(CommandTable table, string name, string key, int index)
    {
        _Table = table;
        Name = name;
        Key = key;
        Index = index;
    }

    /// <summary>
    /// The heading.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// What refers to this column from outside the command. Defaults to the heading with the
    /// whitespace taken out, and is matched without regard to case.
    /// </summary>
    public string Key { get; private set; }

    /// <summary>
    /// Where this column is in the table, counting from zero.
    /// </summary>
    public int Index { get; }

    /// <summary>
    /// Does the value in this column identify the row?
    /// </summary>
    public bool IsKey { get; private set; }

    /// <summary>
    /// Is the value in this column an address that can be opened?
    /// </summary>
    public bool IsLink { get; private set; }

    /// <summary>
    /// Is this column carried with the row but left out when the table is drawn as a list?
    /// </summary>
    /// <remarks>
    /// An id or an address that would waste the width of a list still has to travel with
    /// the row, because it is what the next command needs.
    /// </remarks>
    public bool IsHidden { get; private set; }

    /// <summary>
    /// How the text sits within the column.
    /// </summary>
    public CommandTableAlignment Alignment { get; private set; } = CommandTableAlignment.Left;

    /// <summary>
    /// The format string used to turn a value into text, or null for the value's own.
    /// </summary>
    public string? Format { get; private set; }

    /// <summary>
    /// Sets the key, for when the one derived from the heading will not do.
    /// </summary>
    /// <param name="key">The key</param>
    public CommandTableColumn WithKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key) == true)
        {
            throw new ArgumentException("A column key cannot be blank.", nameof(key));
        }

        if (_Table.IsKeyTakenByAnotherColumn(key, this) == true)
        {
            throw new InvalidOperationException(
                $"The table already has a column with the key '{key}'.");
        }

        Key = key;

        return this;
    }

    /// <summary>
    /// Says that the value in this column identifies the row.
    /// </summary>
    /// <remarks>
    /// A table has one such column. Marking a second one throws rather than quietly moving
    /// the mark, because whichever was meant, one of the two calls is a mistake.
    /// </remarks>
    public CommandTableColumn AsKey()
    {
        var existing = _Table.KeyColumn;

        if (existing is not null && ReferenceEquals(existing, this) == false)
        {
            throw new InvalidOperationException(
                $"Column '{existing.Name}' already identifies the row. " +
                "A table has one key column.");
        }

        IsKey = true;

        return this;
    }

    /// <summary>
    /// Says that the value in this column is an address that can be opened.
    /// </summary>
    public CommandTableColumn AsLink()
    {
        IsLink = true;

        return this;
    }

    /// <summary>
    /// Carries this column with the row without drawing it in the list.
    /// </summary>
    public CommandTableColumn Hidden()
    {
        IsHidden = true;

        return this;
    }

    /// <summary>
    /// Puts the text against the right edge of the column.
    /// </summary>
    public CommandTableColumn AlignRight()
    {
        Alignment = CommandTableAlignment.Right;

        return this;
    }

    /// <summary>
    /// Sets the format string used to turn a value into text.
    /// </summary>
    /// <param name="format">A format string, such as "yyyy-MM-dd" or "N0"</param>
    public CommandTableColumn WithFormat(string format)
    {
        Format = string.IsNullOrEmpty(format) == true ? null : format;

        return this;
    }

    /// <summary>
    /// Turns a value into the text this column shows for it.
    /// </summary>
    /// <remarks>
    /// The value stays what it was. Only the text is formatted, which is what lets a column
    /// of dates be sorted as dates while being shown however the command likes.
    /// </remarks>
    /// <param name="value">The value</param>
    /// <returns>The text, which is empty for a null</returns>
    public string GetText(object? value)
    {
        if (value is null)
        {
            return string.Empty;
        }

        if (value is string text)
        {
            return text;
        }

        if (value is IFormattable formattable)
        {
            return formattable.ToString(Format, CultureInfo.CurrentCulture) ?? string.Empty;
        }

        return value.ToString() ?? string.Empty;
    }

    /// <summary>
    /// The key a heading gets when none is given: the heading with the whitespace taken out.
    /// </summary>
    internal static string GetDefaultKey(string name)
    {
        return string.Concat((name ?? string.Empty).Where(x => char.IsWhiteSpace(x) == false));
    }

    /// <inheritdoc />
    public override string ToString() => Name;
}
