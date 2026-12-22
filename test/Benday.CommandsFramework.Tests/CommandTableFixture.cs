using System.Globalization;

using Benday.CommandsFramework.DataFormatting;

namespace Benday.CommandsFramework.Tests;

/// <summary>
/// Tests the table a command hands over as rows. The point of it is that the rows survive:
/// values stay values, a column can be referred to by a key that outlives its heading, and
/// the text is what TableFormatter would have written.
/// </summary>
public class CommandTableFixture
{
    private static CommandTable GetTable()
    {
        var table = new CommandTable("Work items");

        table.AddColumn("Id").AsKey().AlignRight();
        table.AddColumn("Title");
        table.AddColumn("Changed").WithFormat("yyyy-MM-dd");
        table.AddColumn("Web Url").AsLink().Hidden();

        table.AddRow(7, "Fix login", new DateTime(2026, 3, 14), "https://example.com/7");
        table.AddRow(1234, "Add export", new DateTime(2025, 11, 2), "https://example.com/1234");

        return table;
    }

    [Fact]
    public void Column_KeyDefaultsToHeadingWithoutWhitespace()
    {
        var table = GetTable();

        Assert.Equal("Web Url", table.Columns[3].Name);
        Assert.Equal("WebUrl", table.Columns[3].Key);
    }

    [Fact]
    public void Column_IsFoundByKeyWithoutRegardToCase()
    {
        var table = GetTable();

        Assert.Same(table.Columns[3], table.GetColumn("weburl"));
        Assert.True(table.TryGetColumn("ID", out var id));
        Assert.Same(table.Columns[0], id);
        Assert.False(table.TryGetColumn("nope", out _));
    }

    [Fact]
    public void GetColumn_UnknownKey_NamesTheKeysThereAre()
    {
        var table = GetTable();

        var ex = Assert.Throws<KeyNotFoundException>(() => table.GetColumn("state"));

        Assert.Contains("'state'", ex.Message);
        Assert.Contains("Id, Title, Changed, WebUrl", ex.Message);
    }

    [Fact]
    public void AddColumn_DuplicateKey_Throws()
    {
        var table = new CommandTable();

        table.AddColumn("Ref Name");

        // differs only by case and a space, which is the same key
        Assert.Throws<InvalidOperationException>(() => table.AddColumn("refname"));
    }

    [Fact]
    public void AddColumn_DuplicateHeading_IsFineWithItsOwnKey()
    {
        var table = new CommandTable();

        table.AddColumn("Id");
        table.AddColumn("Id", "ParentId");

        Assert.Equal(new[] { "Id", "ParentId" }, table.Columns.Select(x => x.Key));
    }

    [Fact]
    public void AddColumn_BlankHeading_NeedsAKey()
    {
        var table = new CommandTable();

        Assert.Throws<ArgumentException>(() => table.AddColumn(" "));

        table.AddColumn(string.Empty, "Marker");

        Assert.Equal("Marker", table.Columns[0].Key);
    }

    [Fact]
    public void AddColumn_AfterRows_Throws()
    {
        var table = GetTable();

        Assert.Throws<InvalidOperationException>(() => table.AddColumn("State"));
    }

    [Fact]
    public void WithKey_TakenByAnotherColumn_Throws()
    {
        var table = new CommandTable();

        table.AddColumn("Id");

        var other = table.AddColumn("Parent");

        Assert.Throws<InvalidOperationException>(() => other.WithKey("ID"));

        // a column can be given the key it already has
        other.WithKey("parent");
    }

    [Fact]
    public void AsKey_SecondColumn_Throws()
    {
        var table = new CommandTable();

        table.AddColumn("Id").AsKey();

        var other = table.AddColumn("Name");

        Assert.Throws<InvalidOperationException>(() => other.AsKey());

        // marking the same column twice is not a second column
        table.Columns[0].AsKey();

        Assert.Same(table.Columns[0], table.KeyColumn);
    }

    [Fact]
    public void AddRow_WrongNumberOfValues_Throws()
    {
        var table = GetTable();

        var ex = Assert.Throws<ArgumentException>(() => table.AddRow(1, "two"));

        Assert.Contains("Expected 4 values but received 2", ex.Message);
    }

    [Fact]
    public void AddRow_CopiesTheValues()
    {
        // arrange -- a caller filling one array over and over, which is what reading a data
        // reader a row at a time looks like
        var table = new CommandTable();

        table.AddColumn("A");
        table.AddColumn("B");

        var buffer = new object?[] { 1, "one" };

        table.AddRow(buffer);

        buffer[0] = 2;
        buffer[1] = "two";

        table.AddRow(buffer);

        // assert
        Assert.Equal(1, table.Rows[0].Values[0]);
        Assert.Equal("one", table.Rows[0].Values[1]);
        Assert.Equal(2, table.Rows[1].Values[0]);
    }

    [Fact]
    public void Row_KeepsTheValueAndFormatsTheText()
    {
        var table = GetTable();

        var row = table.Rows[0];

        // the value is still a date, so it sorts as one
        Assert.Equal(new DateTime(2026, 3, 14), row.GetValue("changed"));
        Assert.Equal("2026-03-14", row.GetText("changed"));

        Assert.Equal(7, row.GetValue("id"));
        Assert.Equal("7", row.KeyText);
    }

    [Fact]
    public void Row_NullValue_IsEmptyText()
    {
        var table = new CommandTable();

        table.AddColumn("A");
        table.AddColumn("B");

        table.AddRow("a", null);

        Assert.Null(table.Rows[0].GetValue("b"));
        Assert.Equal(string.Empty, table.Rows[0].GetText("b"));
    }

    [Fact]
    public void Row_KeyText_IsNullWithoutAKeyColumn()
    {
        var table = new CommandTable();

        table.AddColumn("A");
        table.AddRow("a");

        Assert.Null(table.KeyColumn);
        Assert.Null(table.Rows[0].KeyText);
    }

    [Fact]
    public void Column_FormatsWithTheCurrentCulture()
    {
        var before = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");

            var table = new CommandTable();
            var column = table.AddColumn("Amount").WithFormat("N2");

            Assert.Equal("1.234,50", column.GetText(1234.5m));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Fact]
    public void ToText_LeavesOutHiddenColumnsAndAlignsRight()
    {
        var table = GetTable();

        var expected =
            "  Id Title      Changed   " + Environment.NewLine +
            "   7 Fix login  2026-03-14" + Environment.NewLine +
            "1234 Add export 2025-11-02" + Environment.NewLine;

        Assert.Equal(expected, table.ToText());
        Assert.DoesNotContain("example.com", table.ToText());
    }

    [Fact]
    public void ToText_RightAlignedHeadingWiderThanValues()
    {
        var table = new CommandTable();

        table.AddColumn("Count").AlignRight();
        table.AddColumn("Kind");
        table.AddRow(3, "csproj");

        var expected =
            "Count Kind  " + Environment.NewLine +
            "    3 csproj" + Environment.NewLine;

        Assert.Equal(expected, table.ToText());
    }

    [Fact]
    public void ToText_NameIsNotPartOfTheText()
    {
        Assert.DoesNotContain("Work items", GetTable().ToText());
    }

    [Fact]
    public void FromTableFormatter_WritesExactlyWhatTheFormatterWrote()
    {
        // arrange -- the promise the one line migration rests on
        var formatter = new TableFormatter();

        formatter.AddColumn("Ref Name");
        formatter.AddColumn("Field Name");
        formatter.AddColumn("Required");

        formatter.AddData("System.Title", "Title", "True");
        formatter.AddData("System.Description", "Description", "False");
        formatter.AddData("Custom.X", null!, "False");

        // act
        var table = CommandTable.FromTableFormatter(formatter, "Fields");

        // assert
        Assert.Equal(formatter.FormatTable(), table.ToText());
        Assert.Equal("Fields", table.Name);
        Assert.Equal(3, table.Rows.Count);
        Assert.Equal("Title", table.Rows[0].GetText("FieldName"));
    }

    [Fact]
    public void FromTableFormatter_NoRows_WritesExactlyWhatTheFormatterWrote()
    {
        var formatter = new TableFormatter();

        formatter.AddColumn("kind");
        formatter.AddColumn("count");

        Assert.Equal(
            formatter.FormatTable(), CommandTable.FromTableFormatter(formatter).ToText());
    }

    [Fact]
    public void FromTableFormatter_RepeatedAndBlankHeadings_GetKeysOfTheirOwn()
    {
        // arrange -- 'select a.id, b.id, count(*)' against a database, where the headings
        // are whatever the server says they are
        var formatter = new TableFormatter();

        formatter.AddColumn("id");
        formatter.AddColumn("ID");
        formatter.AddColumn(string.Empty);
        formatter.AddColumn("id");

        formatter.AddData("1", "2", "3", "4");

        // act
        var table = CommandTable.FromTableFormatter(formatter);

        // assert -- the headings are untouched and every column can still be reached
        Assert.Equal(new[] { "id", "ID", "", "id" }, table.Columns.Select(x => x.Name));
        Assert.Equal(new[] { "id", "ID_2", "Column3", "id_3" }, table.Columns.Select(x => x.Key));
        Assert.Equal("4", table.Rows[0].GetText("id_3"));
        Assert.Equal(formatter.FormatTable(), table.ToText());
    }

    private sealed record Repo(string Name, Guid Id, string WebUrl);

    [Fact]
    public void From_BuildsARowPerItemAndKeepsTheItem()
    {
        // arrange
        var repos = new[]
        {
            new Repo("alpha", Guid.NewGuid(), "https://example.com/alpha"),
            new Repo("beta", Guid.NewGuid(), "https://example.com/beta")
        };

        // act
        CommandTable table = CommandTable.From(repos, "Repositories")
            .Column("Name", x => x.Name)
            .Column("Id", x => x.Id).AsKey().Hidden()
            .Column("Url", "Link", x => x.WebUrl).AsLink();

        // assert
        Assert.Equal("Repositories", table.Name);
        Assert.Equal(2, table.Rows.Count);
        Assert.Same(repos[1], table.Rows[1].Item);
        Assert.Equal(repos[1].Id, table.Rows[1].GetValue("id"));
        Assert.Same(table.Columns[1], table.KeyColumn);
        Assert.True(table.Columns[1].IsHidden);
        Assert.True(table.GetColumn("link").IsLink);
        Assert.False(table.Columns[0].IsLink);
    }

    [Fact]
    public void From_ReadsTheListOnce()
    {
        // arrange -- a query handed in as the list should run once
        var reads = 0;

        IEnumerable<int> Numbers()
        {
            reads++;

            yield return 1;
            yield return 2;
        }

        var builder = CommandTable.From(Numbers()).Column("N", x => x);

        // act
        var first = builder.Build();
        var second = builder.Build();

        // assert
        Assert.Same(first, second);
        Assert.Equal(1, reads);
        Assert.Equal(2, first.Rows.Count);
    }

    [Fact]
    public void From_ConfiguringBeforeAnyColumn_Throws()
    {
        var builder = CommandTable.From(new[] { 1 });

        Assert.Throws<InvalidOperationException>(() => builder.AsKey());
    }

    [Fact]
    public void From_ChangingAfterBuild_Throws()
    {
        var builder = CommandTable.From(new[] { 1 }).Column("N", x => x);

        builder.Build();

        Assert.Throws<InvalidOperationException>(() => builder.Column("M", x => x));
        Assert.Throws<InvalidOperationException>(() => builder.Hidden());
    }
}
