using Benday.CommandsFramework;
using Benday.CommandsFramework.DataFormatting;
using Benday.CommandsFramework.Samples;
using Benday.CommandsFramework.Tui.Model;

namespace Benday.CommandsFramework.Tui.Tests;

/// <summary>
/// Tests what happens to a table a command writes while it runs inside the interface: the
/// rows are kept, and the transcript still reads the way a console would have shown it.
/// </summary>
public class TuiTableOutputFixture
{
    private static CommandTable GetTable(int rows)
    {
        var table = new CommandTable("Numbers");

        table.AddColumn("N").AlignRight();
        table.AddColumn("Name");

        for (var index = 1; index <= rows; index++)
        {
            table.AddRow(index, $"item {index}");
        }

        return table;
    }

    [Fact]
    public void WriteTable_KeepsTheRows_AndWritesTheTextALineAtATime()
    {
        // arrange
        var output = new TuiTextOutputProvider();
        var announced = new List<CommandTable>();
        var lines = new List<TuiOutputLine>();

        output.TableWritten += announced.Add;
        output.LineWritten += lines.Add;

        var table = GetTable(2);

        // act
        output.WriteLine("Before");
        output.WriteTable(table);
        output.WriteLine("After");

        // assert
        Assert.Same(table, Assert.Single(output.Tables));
        Assert.Same(table, Assert.Single(announced));

        Assert.Equal(
            new[] { "Before", "N Name  ", "1 item 1", "2 item 2", "", "After" },
            output.Lines.Select(x => x.Text));

        Assert.All(output.Lines, x => Assert.Equal(TuiOutputChannel.Result, x.Channel));
        Assert.Equal(6, lines.Count);
    }

    [Fact]
    public void WriteTable_WithALimit_WritesTheFirstRowsAndSaysHowManyThereAre()
    {
        // arrange
        var output = new TuiTextOutputProvider { InlineTableRowLimit = 3 };

        // act
        output.WriteTable(GetTable(50));

        // assert -- the transcript is short, and the table still has everything
        Assert.Equal(
            new[] { " N Name   ", " 1 item 1 ", " 2 item 2 ", " 3 item 3 " },
            output.GetLines(TuiOutputChannel.Result).Take(4));

        Assert.Equal(
            new[] { "Showing 3 of 50 rows." }, output.GetLines(TuiOutputChannel.Status));

        Assert.Equal(50, output.Tables[0].Rows.Count);
    }

    [Fact]
    public void WriteTable_UnderTheLimit_SaysNothingExtra()
    {
        var output = new TuiTextOutputProvider { InlineTableRowLimit = 10 };

        output.WriteTable(GetTable(2));

        Assert.Empty(output.GetLines(TuiOutputChannel.Status));
        Assert.Equal(4, output.Lines.Count);
    }

    [Fact]
    public void Clear_ForgetsTheTables()
    {
        var output = new TuiTextOutputProvider();

        output.WriteTable(GetTable(1));
        output.Clear();

        Assert.Empty(output.Tables);
        Assert.Empty(output.Lines);
    }

    [Fact]
    public async Task ARunHandsBackTheTablesTheCommandWrote()
    {
        // arrange
        var options = new DefaultProgramOptions
        {
            ApplicationName = "Sample Tool",
            OutputProvider = new StringBuilderTextOutputProvider(),
            UsesConfiguration = false,
            ArgumentSyntax = ArgumentSyntax.Posix
        };

        var runner = new TuiCommandRunner(options, typeof(SampleCommand1).Assembly);

        // act
        var result = await runner.RunAsync(
            new[] { ApplicationConstants.CommandName_Table },
            TestContext.Current.CancellationToken);

        // assert
        Assert.True(result.IsSuccess);

        var table = Assert.Single(result.Tables);

        Assert.Equal("Widgets", table.Name);
        Assert.Equal(3, table.Rows.Count);
        Assert.Equal("https://example.com/widgets/12", table.Rows[1].GetText("url"));

        // and the transcript reads as it would have on a console
        Assert.Contains(result.Output, x => x.Text == "Widgets:");
        Assert.Contains(result.Output, x => x.Text.StartsWith("104 Grommet"));

        // the tool's own provider was never written to
        Assert.Empty(((StringBuilderTextOutputProvider)options.OutputProvider).Tables);
    }

    [Fact]
    public async Task EachRunStartsWithNoTables()
    {
        var options = new DefaultProgramOptions
        {
            ApplicationName = "Sample Tool",
            OutputProvider = new StringBuilderTextOutputProvider(),
            UsesConfiguration = false,
            ArgumentSyntax = ArgumentSyntax.Posix
        };

        var runner = new TuiCommandRunner(options, typeof(SampleCommand1).Assembly);

        var first = await runner.RunAsync(
            new[] { ApplicationConstants.CommandName_Table },
            TestContext.Current.CancellationToken);

        var second = await runner.RunAsync(
            new[] { ApplicationConstants.CommandName_Table },
            TestContext.Current.CancellationToken);

        // the first result still has its own, and the second did not inherit it
        Assert.Single(first.Tables);
        Assert.Single(second.Tables);
        Assert.NotSame(first.Tables[0], second.Tables[0]);
    }
}
