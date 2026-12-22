using Benday.CommandsFramework.DataFormatting;
using Benday.CommandsFramework.Tui.Model;

namespace Benday.CommandsFramework.Tui.Tests;

/// <summary>
/// Tests the view over a table: which rows show, in what order, and which is selected.
/// None of it needs a terminal, which is the point of it being here and not in the screen.
/// </summary>
public class TuiResultTableFixture
{
    private static CommandTable GetTable()
    {
        var table = new CommandTable("Work items");

        table.AddColumn("Id").AsKey().AlignRight();
        table.AddColumn("Title");
        table.AddColumn("State");
        table.AddColumn("Changed").WithFormat("yyyy-MM-dd");
        table.AddColumn("Url").AsLink().Hidden();

        table.AddRow(9, "Fix login page", "Active", new DateTime(2026, 3, 14), "https://example.com/9");
        table.AddRow(10, "add export", "Closed", new DateTime(2025, 11, 2), "https://example.com/10");
        table.AddRow(100, "Login audit", "Active", new DateTime(2026, 1, 30), "not an address");
        table.AddRow(2, "Zebra crossing", "New", null, null);

        return table;
    }

    private static int[] Ids(TuiResultTable view) =>
        view.Rows.Select(x => (int)x.GetValue("id")!).ToArray();

    [Fact]
    public void StartsInTheOrderTheCommandWrote_WithHiddenColumnsLeftOut()
    {
        var view = new TuiResultTable(GetTable());

        Assert.Equal("Work items", view.Title);
        Assert.Equal(new[] { 9, 10, 100, 2 }, Ids(view));
        Assert.Equal(new[] { "Id", "Title", "State", "Changed" }, view.Columns.Select(x => x.Name));
        Assert.Equal(0, view.SelectedIndex);
        Assert.Equal("4 rows", view.GetSummary());
    }

    [Fact]
    public void Title_FallsBackWhenTheTableHasNoName()
    {
        Assert.Equal("Results", new TuiResultTable(new CommandTable()).Title);
    }

    [Fact]
    public void Sort_NumbersSortAsNumbers()
    {
        // arrange -- as text this would be 10, 100, 2, 9
        var view = new TuiResultTable(GetTable());

        // act
        view.SortBy(view.Columns[0]);

        // assert
        Assert.Equal(new[] { 2, 9, 10, 100 }, Ids(view));

        view.ReverseSort();

        Assert.Equal(new[] { 100, 10, 9, 2 }, Ids(view));
        Assert.True(view.IsSortDescending);
    }

    [Fact]
    public void Sort_DatesSortAsDates_AndNothingComesFirst()
    {
        var view = new TuiResultTable(GetTable());

        view.SortBy(view.Columns[3]);

        Assert.Equal(new[] { 2, 10, 100, 9 }, Ids(view));
    }

    [Fact]
    public void Sort_TextIgnoresCase()
    {
        // arrange -- 'add export' is lower case and would sort last by character code
        var view = new TuiResultTable(GetTable());

        view.SortBy(view.Columns[1]);

        Assert.Equal(new[] { 10, 9, 100, 2 }, Ids(view));
    }

    [Fact]
    public void Sort_EqualValuesKeepTheirOrder()
    {
        var view = new TuiResultTable(GetTable());

        view.SortBy(view.Columns[2]);

        // the two Active rows stay 9 then 100
        Assert.Equal(new[] { 9, 100, 10, 2 }, Ids(view));
    }

    [Fact]
    public void SortByNextColumn_GoesThroughTheColumnsAndBackToUnsorted()
    {
        var view = new TuiResultTable(GetTable());

        var seen = new List<string?>();

        for (var index = 0; index < 5; index++)
        {
            view.SortByNextColumn();
            seen.Add(view.SortColumn?.Name);
        }

        Assert.Equal(new[] { "Id", "Title", "State", "Changed", null }, seen);
        Assert.Equal(new[] { 9, 10, 100, 2 }, Ids(view));
    }

    [Fact]
    public void ReverseSort_DoesNothingWhenNotSorted()
    {
        var view = new TuiResultTable(GetTable());

        view.ReverseSort();

        Assert.Null(view.SortColumn);
        Assert.False(view.IsSortDescending);
    }

    [Fact]
    public void Sort_MixedValuesFallBackToText()
    {
        var table = new CommandTable();

        table.AddColumn("Value");
        table.AddRow(10);
        table.AddRow("apple");
        table.AddRow(Guid.Empty);

        var view = new TuiResultTable(table);

        view.SortBy(view.Columns[0]);

        Assert.Equal(
            new[] { "00000000-0000-0000-0000-000000000000", "10", "apple" },
            view.Rows.Select(x => x.GetText("value")));
    }

    [Fact]
    public void Filter_KeepsRowsContainingEveryWord_WithoutRegardToCase()
    {
        var view = new TuiResultTable(GetTable());

        view.SetFilter("LOGIN");

        Assert.Equal(new[] { 9, 100 }, Ids(view));
        Assert.Equal("2 of 4 rows matching 'LOGIN'", view.GetSummary());

        // the words can be in different columns
        view.SetFilter("login  2026-01");

        Assert.Equal(new[] { 100 }, Ids(view));
    }

    [Fact]
    public void Filter_DoesNotMatchScatteredLetters()
    {
        // arrange -- 'fxl' is in 'Fix login' in order, which is how a command is found by
        // name and is not how a row of data should be
        var view = new TuiResultTable(GetTable());

        view.SetFilter("fxl");

        Assert.Empty(view.Rows);
        Assert.Null(view.SelectedRow);
    }

    [Fact]
    public void Filter_DoesNotLookInHiddenColumns()
    {
        var view = new TuiResultTable(GetTable());

        view.SetFilter("example.com");

        Assert.Empty(view.Rows);
    }

    [Fact]
    public void Filter_Cleared_BringsEveryRowBack()
    {
        var view = new TuiResultTable(GetTable());

        view.SetFilter("login");
        view.SetFilter("  ");

        Assert.False(view.HasFilter);
        Assert.Equal(4, view.Rows.Count);
    }

    [Fact]
    public void Selection_StaysOnItsRowThroughSortAndFilter()
    {
        // arrange
        var view = new TuiResultTable(GetTable());

        view.Move(2);

        Assert.Equal(100, view.SelectedRow!.GetValue("id"));

        // act, assert
        view.SortBy(view.Columns[0], descending: true);

        Assert.Equal(100, view.SelectedRow!.GetValue("id"));
        Assert.Equal(0, view.SelectedIndex);

        view.SetFilter("login");

        Assert.Equal(100, view.SelectedRow!.GetValue("id"));

        // filtered out from under the selection, the first row takes it
        view.SetFilter("zebra");

        Assert.Equal(2, view.SelectedRow!.GetValue("id"));
    }

    [Fact]
    public void Move_StopsAtEitherEnd()
    {
        var view = new TuiResultTable(GetTable());

        view.Move(-5);
        Assert.Equal(0, view.SelectedIndex);

        view.Move(50);
        Assert.Equal(3, view.SelectedIndex);

        view.MoveToFirst();
        Assert.Equal(0, view.SelectedIndex);

        view.MoveToLast();
        Assert.Equal(3, view.SelectedIndex);
    }

    [Fact]
    public void GetVisibleRows_ScrollsToKeepTheSelectionInView()
    {
        // arrange
        var table = new CommandTable();

        table.AddColumn("N");

        for (var index = 0; index < 20; index++)
        {
            table.AddRow(index);
        }

        var view = new TuiResultTable(table);

        int[] Visible() => view.GetVisibleRows(5).Select(x => (int)x.Values[0]!).ToArray();

        // act, assert
        Assert.Equal(new[] { 0, 1, 2, 3, 4 }, Visible());

        view.Move(6);
        Assert.Equal(new[] { 2, 3, 4, 5, 6 }, Visible());

        view.Move(-1);
        Assert.Equal(new[] { 2, 3, 4, 5, 6 }, Visible());

        view.MoveToFirst();
        Assert.Equal(new[] { 0, 1, 2, 3, 4 }, Visible());

        view.MoveToLast();
        Assert.Equal(new[] { 15, 16, 17, 18, 19 }, Visible());

        // a taller window does not leave the list scrolled past its end
        Assert.Equal(20, view.GetVisibleRows(50).Count);
        Assert.Equal(0, view.TopIndex);
    }

    [Fact]
    public void GetSelectedLink_OnlyOffersAWebAddress()
    {
        var view = new TuiResultTable(GetTable());

        Assert.Equal("Url", view.LinkColumn!.Name);
        Assert.Equal("https://example.com/9", view.GetSelectedLink());

        view.Move(2);
        Assert.Null(view.GetSelectedLink());

        view.Move(1);
        Assert.Null(view.GetSelectedLink());
    }

    [Fact]
    public void CopyText_IsTheKey_OrTheRowWhenThereIsNoKey()
    {
        var view = new TuiResultTable(GetTable());

        Assert.Equal("9", view.GetSelectedKeyText());
        Assert.Equal(
            "9\tFix login page\tActive\t2026-03-14\thttps://example.com/9",
            view.GetSelectedRowText());

        var plain = new CommandTable();

        plain.AddColumn("A");
        plain.AddColumn("B");
        plain.AddRow("one", "two\nlines");

        // a line break in a cell would split the row in two when pasted
        Assert.Equal("one\ttwo lines", new TuiResultTable(plain).GetSelectedKeyText());
    }

    [Fact]
    public void Detail_HasEveryColumn_HiddenOnesIncluded()
    {
        var view = new TuiResultTable(GetTable());

        var detail = view.GetSelectedDetail();

        Assert.Equal(new[] { "Id", "Title", "State", "Changed", "Url" }, detail.Select(x => x.Key));
        Assert.Equal("https://example.com/9", detail[4].Value);
    }

    [Fact]
    public void EmptyTable_HasNothingSelectedAndDoesNotThrow()
    {
        var table = new CommandTable();

        table.AddColumn("A");

        var view = new TuiResultTable(table);

        view.Move(1);
        view.SortByNextColumn();
        view.SetFilter("x");

        Assert.Null(view.SelectedRow);
        Assert.Null(view.GetSelectedKeyText());
        Assert.Null(view.GetSelectedLink());
        Assert.Empty(view.GetSelectedDetail());
        Assert.Empty(view.GetVisibleRows(10));
    }
}
