using System.Globalization;

using Benday.CommandsFramework.DataFormatting;

namespace Benday.CommandsFramework.Tui.Model;

/// <summary>
/// A table a command produced, as something to look through: which rows are showing, in what
/// order, and which one is selected.
/// </summary>
/// <remarks>
/// Everything a key press decides is a method here, and nothing here draws. The table itself
/// is never changed -- sorting and filtering are a view over it.
/// </remarks>
public sealed class TuiResultTable
{
    private List<CommandTableRow> _Rows;

    /// <summary>
    /// Constructor.
    /// </summary>
    /// <param name="table">The table</param>
    public TuiResultTable(CommandTable table)
    {
        ArgumentNullException.ThrowIfNull(table);

        Table = table;
        Columns = table.VisibleColumns.ToList();
        _Rows = table.Rows.ToList();
    }

    /// <summary>
    /// The table this is a view over.
    /// </summary>
    public CommandTable Table { get; }

    /// <summary>
    /// What to call it.
    /// </summary>
    public string Title =>
        string.IsNullOrWhiteSpace(Table.Name) == true ? "Results" : Table.Name;

    /// <summary>
    /// The columns drawn in the list. Hidden ones are left out here and shown in the detail.
    /// </summary>
    public IReadOnlyList<CommandTableColumn> Columns { get; }

    /// <summary>
    /// The rows that match the filter, in the current order.
    /// </summary>
    public IReadOnlyList<CommandTableRow> Rows => _Rows;

    /// <summary>
    /// How many rows the table has, whatever the filter says.
    /// </summary>
    public int TotalRowCount => Table.Rows.Count;

    /// <summary>
    /// What the rows are filtered by. Empty for no filter.
    /// </summary>
    public string Filter { get; private set; } = string.Empty;

    /// <summary>
    /// Is a filter narrowing the rows?
    /// </summary>
    public bool HasFilter => Filter.Length > 0;

    /// <summary>
    /// The column the rows are sorted by, or null for the order the command wrote them in.
    /// </summary>
    public CommandTableColumn? SortColumn { get; private set; }

    /// <summary>
    /// Is the sort largest first?
    /// </summary>
    public bool IsSortDescending { get; private set; }

    /// <summary>
    /// Which of Rows is selected. Zero when there are none.
    /// </summary>
    public int SelectedIndex { get; private set; }

    /// <summary>
    /// The first of Rows that is on screen.
    /// </summary>
    public int TopIndex { get; private set; }

    /// <summary>
    /// The selected row, or null when no rows match.
    /// </summary>
    public CommandTableRow? SelectedRow =>
        SelectedIndex >= 0 && SelectedIndex < _Rows.Count ? _Rows[SelectedIndex] : null;

    /// <summary>
    /// Moves the selection by a number of rows, stopping at either end.
    /// </summary>
    /// <param name="delta">How many rows, negative for up</param>
    public void Move(int delta)
    {
        SelectedIndex = _Rows.Count == 0
            ? 0
            : Math.Min(Math.Max(SelectedIndex + delta, 0), _Rows.Count - 1);
    }

    /// <summary>
    /// Selects the first row.
    /// </summary>
    public void MoveToFirst() => Move(-_Rows.Count);

    /// <summary>
    /// Selects the last row.
    /// </summary>
    public void MoveToLast() => Move(_Rows.Count);

    /// <summary>
    /// The rows to draw in a list of a given height, scrolled so the selection is among them.
    /// </summary>
    /// <param name="height">How many rows there is room for</param>
    public IReadOnlyList<CommandTableRow> GetVisibleRows(int height)
    {
        height = Math.Max(height, 1);

        if (SelectedIndex < TopIndex)
        {
            TopIndex = SelectedIndex;
        }
        else if (SelectedIndex >= TopIndex + height)
        {
            TopIndex = SelectedIndex - height + 1;
        }

        // a filter or a taller window can leave empty space under the last row
        TopIndex = Math.Max(Math.Min(TopIndex, _Rows.Count - height), 0);

        return _Rows.Skip(TopIndex).Take(height).ToList();
    }

    /// <summary>
    /// Narrows the rows to those that contain every word of the filter.
    /// </summary>
    /// <remarks>
    /// Each word has to appear in the row somewhere, in any visible column and without
    /// regard to case. A word has to appear whole and unbroken: letters scattered through a
    /// row are how a command is found by name, and applied to rows of data that matches
    /// nearly everything.
    /// </remarks>
    /// <param name="filter">What was typed</param>
    public void SetFilter(string? filter)
    {
        var selected = SelectedRow;

        Filter = (filter ?? string.Empty).Trim();

        Refresh(selected);
    }

    /// <summary>
    /// Sorts by a column.
    /// </summary>
    /// <param name="column">The column, or null for the order the command wrote</param>
    /// <param name="descending">Largest first</param>
    public void SortBy(CommandTableColumn? column, bool descending = false)
    {
        var selected = SelectedRow;

        SortColumn = column;
        IsSortDescending = column is not null && descending;

        Refresh(selected);
    }

    /// <summary>
    /// Sorts by the column after the one sorted by now, and after the last column goes back
    /// to the order the command wrote the rows in.
    /// </summary>
    public void SortByNextColumn()
    {
        if (Columns.Count == 0)
        {
            return;
        }

        var index = SortColumn is null ? -1 : IndexOf(SortColumn);

        SortBy(index + 1 < Columns.Count ? Columns[index + 1] : null);
    }

    /// <summary>
    /// Turns the sort the other way up. Does nothing when the rows are not sorted.
    /// </summary>
    public void ReverseSort()
    {
        if (SortColumn is not null)
        {
            SortBy(SortColumn, IsSortDescending == false);
        }
    }

    /// <summary>
    /// The column whose value is an address to open, or null when the table has none.
    /// </summary>
    public CommandTableColumn? LinkColumn =>
        Table.Columns.FirstOrDefault(x => x.IsLink == true);

    /// <summary>
    /// The selected row's address, or null when there is nothing that can be opened.
    /// </summary>
    public string? GetSelectedLink()
    {
        var column = LinkColumn;
        var row = SelectedRow;

        if (column is null || row is null)
        {
            return null;
        }

        var address = row.GetText(column).Trim();

        return BrowserLauncher.CanOpen(address) == true ? address : null;
    }

    /// <summary>
    /// What identifies the selected row, for copying: the key column's text, or the whole
    /// row when the table has no key column. Null when no row is selected.
    /// </summary>
    public string? GetSelectedKeyText()
    {
        return SelectedRow?.KeyText ?? GetSelectedRowText();
    }

    /// <summary>
    /// The selected row as tab separated text, hidden columns included, which is what pastes
    /// into a spreadsheet as a row. Null when no row is selected.
    /// </summary>
    public string? GetSelectedRowText()
    {
        var row = SelectedRow;

        return row is null
            ? null
            : string.Join(
                "\t", Table.Columns.Select(x => TuiLayout.ToSingleLine(row.GetText(x))));
    }

    /// <summary>
    /// Every column of the selected row, hidden ones included, as heading and text.
    /// </summary>
    public IReadOnlyList<KeyValuePair<string, string>> GetSelectedDetail()
    {
        var row = SelectedRow;

        if (row is null)
        {
            return [];
        }

        return Table.Columns
            .Select(x => new KeyValuePair<string, string>(x.Name, row.GetText(x)))
            .ToList();
    }

    /// <summary>
    /// What can be done with a row, or null when rows here are only for looking at.
    /// </summary>
    public TuiRowActionSource? Actions { get; set; }

    /// <summary>
    /// Is there anything declared that could be done with a row of this table?
    /// </summary>
    public bool HasActions => Actions is not null && Actions.HasActionsFor(Table) == true;

    /// <summary>
    /// What can be done with the selected row. Empty when nothing can, or no row is selected.
    /// </summary>
    public IReadOnlyList<TuiRowAction> GetSelectedActions()
    {
        var row = SelectedRow;

        return Actions is null || row is null ? [] : Actions.GetActions(Table, row);
    }

    /// <summary>
    /// What enter does to the selected row: the first action that can be run on it, or null.
    /// </summary>
    public TuiRowAction? GetDefaultAction()
    {
        return GetSelectedActions().FirstOrDefault(x => x.IsAvailable == true);
    }

    /// <summary>
    /// Takes on another view's filter, sort and selection, for showing the same table again
    /// after it has been fetched afresh.
    /// </summary>
    /// <remarks>
    /// The sort is found again by the column's key and the selection by the row's key,
    /// because the columns and rows are new objects even when nothing about them changed.
    /// A table with no key column keeps the selection where it was in the list.
    /// </remarks>
    /// <param name="other">The view being replaced</param>
    public void CopyViewFrom(TuiResultTable other)
    {
        ArgumentNullException.ThrowIfNull(other);

        Filter = other.Filter;

        SortColumn = other.SortColumn is null
            ? null
            : Columns.FirstOrDefault(
                x => ArgumentCollection.ArgumentNameComparer.Equals(x.Key, other.SortColumn.Key));

        IsSortDescending = SortColumn is not null && other.IsSortDescending;

        Refresh(null);

        var key = other.SelectedRow?.KeyText;

        var index = key is null
            ? -1
            : _Rows.FindIndex(x => string.Equals(x.KeyText, key, StringComparison.Ordinal));

        SelectedIndex = 0;

        Move(index >= 0 ? index : other.SelectedIndex);
    }

    /// <summary>
    /// One line saying what is being shown: how many rows, narrowed by what, in what order.
    /// </summary>
    public string GetSummary()
    {
        var count = HasFilter == true
            ? $"{_Rows.Count} of {TotalRowCount} rows matching '{Filter}'"
            : TotalRowCount == 1 ? "1 row" : $"{TotalRowCount} rows";

        if (SortColumn is null)
        {
            return count;
        }

        var direction = IsSortDescending == true ? "descending" : "ascending";

        return $"{count}, sorted by {SortColumn.Name} {direction}";
    }

    private int IndexOf(CommandTableColumn column)
    {
        for (var index = 0; index < Columns.Count; index++)
        {
            if (ReferenceEquals(Columns[index], column) == true)
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>
    /// Works the rows out again, and keeps the selection on the row it was on when that row
    /// is still showing.
    /// </summary>
    private void Refresh(CommandTableRow? selected)
    {
        IEnumerable<CommandTableRow> rows = Table.Rows;

        if (HasFilter == true)
        {
            var words = Filter.Split(
                new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

            rows = rows.Where(row => words.All(word => Contains(row, word)));
        }

        if (SortColumn is not null)
        {
            var column = SortColumn;

            // both of these keep rows that compare equal in the order they were in
            rows = IsSortDescending == true
                ? rows.OrderByDescending(x => x.GetValue(column), new ValueComparer(column))
                : rows.OrderBy(x => x.GetValue(column), new ValueComparer(column));
        }

        _Rows = rows.ToList();

        var index = selected is null ? -1 : _Rows.IndexOf(selected);

        SelectedIndex = Math.Max(index, 0);
        TopIndex = 0;
    }

    private bool Contains(CommandTableRow row, string word)
    {
        return Columns.Any(
            x => row.GetText(x).IndexOf(word, StringComparison.CurrentCultureIgnoreCase) >= 0);
    }

    /// <summary>
    /// Orders the values of a column.
    /// </summary>
    /// <remarks>
    /// Values are compared as what they are, which is the reason a table holds values and
    /// not text: 9 comes before 10, and March comes before November of the same year. Text
    /// is compared the way a person would order it, without regard to case. Anything that
    /// cannot be compared as itself is compared as the text the column shows for it.
    /// Nothing comes first.
    /// </remarks>
    private sealed class ValueComparer : IComparer<object?>
    {
        private readonly CommandTableColumn _Column;

        public ValueComparer(CommandTableColumn column)
        {
            _Column = column;
        }

        public int Compare(object? x, object? y)
        {
            if (x is null || y is null)
            {
                return x is null ? (y is null ? 0 : -1) : 1;
            }

            if (x is string || y is string)
            {
                return CompareText(x, y);
            }

            if (IsNumber(x) == true && IsNumber(y) == true)
            {
                try
                {
                    return Convert.ToDecimal(x, CultureInfo.InvariantCulture)
                        .CompareTo(Convert.ToDecimal(y, CultureInfo.InvariantCulture));
                }
                catch (OverflowException)
                {
                    return Convert.ToDouble(x, CultureInfo.InvariantCulture)
                        .CompareTo(Convert.ToDouble(y, CultureInfo.InvariantCulture));
                }
            }

            if (x.GetType() == y.GetType() && x is IComparable comparable)
            {
                return comparable.CompareTo(y);
            }

            return CompareText(x, y);
        }

        private int CompareText(object x, object y)
        {
            return string.Compare(
                _Column.GetText(x),
                _Column.GetText(y),
                StringComparison.CurrentCultureIgnoreCase);
        }

        private static bool IsNumber(object value)
        {
            return value is byte or sbyte or short or ushort or int or uint or long or ulong
                or float or double or decimal;
        }
    }
}
