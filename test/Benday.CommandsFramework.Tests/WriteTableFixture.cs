using Benday.CommandsFramework.DataFormatting;
using Benday.CommandsFramework.Samples;

namespace Benday.CommandsFramework.Tests;

/// <summary>
/// Tests a command writing a table. A console must show what it always showed, and anything
/// that wants the rows must get them.
/// </summary>
public class WriteTableFixture
{
    private static SampleTableCommand GetCommand(
        ITextOutputProvider output, params string[] args)
    {
        var executionInfo = new ArgumentCollectionFactory().Parse(
            Utilities.GetStringArray(
                new[] { ApplicationConstants.CommandName_Table }.Concat(args).ToArray()));

        return new SampleTableCommand(executionInfo, output);
    }

    [Fact]
    public async Task Table_IsRecordedForAssertions()
    {
        // arrange
        var output = new StringBuilderTextOutputProvider();

        using var command = GetCommand(output);

        // act
        var result = await command.ExecuteAsync(TestContext.Current.CancellationToken);

        // assert -- a test asserts on the rows, not on how they were padded
        Assert.True(result.IsSuccess);

        var table = Assert.Single(output.Tables);

        Assert.Equal("Widgets", table.Name);
        Assert.Equal(3, table.Rows.Count);
        Assert.Equal(104, table.Rows[2].GetValue("id"));
        Assert.Equal("Grommet", table.Rows[2].GetText("WidgetName"));
        Assert.Equal("https://example.com/widgets/104", table.Rows[2].GetText("url"));
    }

    [Fact]
    public async Task Table_IsWrittenToTheResultAsText_InWriteOrder()
    {
        // arrange
        var output = new StringBuilderTextOutputProvider();

        using var command = GetCommand(output);

        // act
        await command.ExecuteAsync(TestContext.Current.CancellationToken);

        // assert -- the heading the command wrote first comes first, and the hidden column
        // is not drawn
        var expected =
            "Widgets:" + Environment.NewLine +
            " Id Widget Name Made      " + Environment.NewLine +
            "  7 Sprocket    2026-03-14" + Environment.NewLine +
            " 12 Flange      2025-11-02" + Environment.NewLine +
            "104 Grommet     2026-01-30" + Environment.NewLine +
            Environment.NewLine;

        Assert.Equal(expected, output.GetResultOutput());
        Assert.Equal(expected, output.GetOutput());
        Assert.Equal(string.Empty, output.GetStatusOutput());
    }

    [Fact]
    public async Task TableFormatter_WritesWhatWriteLineOfFormatTableWrote()
    {
        // arrange -- what the command printed before it was changed to call WriteTable()
        var formatter = new TableFormatter();

        formatter.AddColumn("Id");
        formatter.AddColumn("Widget Name");
        formatter.AddData("7", "Sprocket");
        formatter.AddData("12", "Flange");
        formatter.AddData("104", "Grommet");

        var before = new StringBuilderTextOutputProvider();

        before.WriteLine("Widgets:");
        before.WriteLine(formatter.FormatTable());

        var output = new StringBuilderTextOutputProvider();

        using var command = GetCommand(
            output, $"--{SampleTableCommand.ArgumentName_UseFormatter}");

        // act
        await command.ExecuteAsync(TestContext.Current.CancellationToken);

        // assert
        Assert.Equal(before.GetOutput(), output.GetOutput());

        var table = Assert.Single(output.Tables);

        Assert.Equal("Widgets", table.Name);
        Assert.Equal("Flange", table.Rows[1].GetText("WidgetName"));
    }

    [Fact]
    public async Task Table_IsSuppressedInQuietMode()
    {
        // arrange -- a table is result output, and quiet mode suppresses result output
        var output = new StringBuilderTextOutputProvider();

        using var command = GetCommand(
            output, $"--{CommandFrameworkConstants.CommandArgName_QuietMode}");

        // act
        await command.ExecuteAsync(TestContext.Current.CancellationToken);

        // assert
        Assert.Empty(output.Tables);
        Assert.Equal(string.Empty, output.GetOutput());
    }

    /// <summary>
    /// A provider written before tables existed: it implements what was abstract then and
    /// nothing else.
    /// </summary>
    private sealed class ProviderFromBeforeTables : ITextOutputProvider
    {
        public List<string> Lines { get; } = new();

        public void WriteLine(string line) => Lines.Add(line);

        public void WriteLine() => Lines.Add(string.Empty);

        public void Write(string message) => Lines.Add(message);
    }

    [Fact]
    public async Task ProviderThatKnowsNothingOfTables_GetsTheText()
    {
        // arrange
        var output = new ProviderFromBeforeTables();

        using var command = GetCommand(output);

        // act
        await command.ExecuteAsync(TestContext.Current.CancellationToken);

        // assert
        Assert.Equal(2, output.Lines.Count);
        Assert.Equal("Widgets:", output.Lines[0]);
        Assert.StartsWith(" Id Widget Name Made", output.Lines[1]);
        Assert.Contains("104 Grommet", output.Lines[1]);
    }
}
