using Benday.CommandsFramework.DataFormatting;
using Benday.CommandsFramework.Tui.Model;
using Benday.CommandsFramework.Tui.Screens;

using Spectre.Console.Testing;

namespace Benday.CommandsFramework.Tui.Tests;

/// <summary>
/// Tests the screen that shows a table, against Spectre's TestConsole: what each key does and
/// what ends up drawn. The decisions are the model's; these are about the keys reaching them.
/// </summary>
public class ResultTableScreenFixture
{
    private static TestConsole GetConsole(int width = 80, int height = 12)
    {
        var console = new TestConsole();

        console.Profile.Width = width;
        console.Profile.Height = height;
        console.Interactive();

        return console;
    }

    private static CommandTable GetTable()
    {
        var table = new CommandTable("Widgets");

        table.AddColumn("Id").AsKey().AlignRight();
        table.AddColumn("Name");
        table.AddColumn("Url").AsLink().Hidden();

        table.AddRow(7, "Sprocket", "https://example.com/7");
        table.AddRow(12, "Flange", "https://example.com/12");
        table.AddRow(104, "Grommet", "https://example.com/104");

        return table;
    }

    private sealed class Screen
    {
        public Screen(CommandTable? table = null, TestConsole? console = null)
        {
            Console = console ?? GetConsole();
            View = new TuiResultTable(table ?? GetTable());
            Subject = new ResultTableScreen(
                Console,
                View,
                text =>
                {
                    Copied.Add(text);

                    return true;
                },
                address =>
                {
                    Opened.Add(address);

                    return true;
                });
        }

        public TestConsole Console { get; }
        public TuiResultTable View { get; }
        public ResultTableScreen Subject { get; }
        public List<string> Copied { get; } = new();
        public List<string> Opened { get; } = new();

        /// <summary>
        /// Shows the screen. The keys pushed beforehand are pressed in order, and the screen
        /// closes when they run out, so the last frame is what the last key left.
        /// </summary>
        public IReadOnlyList<string> Show()
        {
            Subject.Show(TestContext.Current.CancellationToken);

            return Subject.LastFrame;
        }
    }

    [Fact]
    public void DrawsTheTable_WithTheFirstRowSelectedAndHiddenColumnsLeftOut()
    {
        // arrange
        var screen = new Screen();

        screen.Console.Input.PushKey(ConsoleKey.Escape);

        // act
        var frame = screen.Show();

        // assert -- exactly as many lines as the window, so the old screen is written over
        Assert.Equal(12, frame.Count);
        Assert.Equal("Widgets", frame[0]);
        Assert.Equal("3 rows", frame[1]);
        Assert.Equal("   Id Name", frame[2]);
        Assert.Equal(">   7 Sprocket", frame[3]);
        Assert.Equal("   12 Flange", frame[4]);
        Assert.Equal("  104 Grommet", frame[5]);
        Assert.Contains("o open", frame[11]);
        Assert.DoesNotContain(frame, x => x.Contains("example.com"));
    }

    [Fact]
    public void ArrowKeysMoveTheSelection()
    {
        var screen = new Screen();

        screen.Console.Input.PushKey(ConsoleKey.DownArrow);
        screen.Console.Input.PushKey(ConsoleKey.DownArrow);
        screen.Console.Input.PushKey(ConsoleKey.UpArrow);
        screen.Console.Input.PushKey(ConsoleKey.Escape);

        var frame = screen.Show();

        Assert.Equal(">  12 Flange", frame[4]);
        Assert.Equal(1, screen.View.SelectedIndex);
    }

    [Fact]
    public void S_SortsByTheNextColumn_AndCapitalS_ReversesIt()
    {
        var screen = new Screen();

        screen.Console.Input.PushText("ssS");
        screen.Console.Input.PushKey(ConsoleKey.Escape);

        var frame = screen.Show();

        Assert.Equal("3 rows, sorted by Name descending", frame[1]);
        Assert.Equal(">   7 Sprocket", frame[3]);
        Assert.Equal("  104 Grommet", frame[4]);
        Assert.Equal("   12 Flange", frame[5]);
    }

    [Fact]
    public void Slash_FiltersAsItIsTyped_AndEscapeClearsItBeforeClosing()
    {
        // arrange
        var screen = new Screen();

        screen.Console.Input.PushText("/gro");

        // act -- the keys run out while the filter is still being typed
        var frame = screen.Show();

        // assert
        Assert.Equal("1 of 3 rows matching 'gro'", frame[1]);
        Assert.Equal("> 104 Grommet", frame[3]);
        Assert.StartsWith("Filter: gro_", frame[11]);

        // enter keeps it; the first escape clears it and the screen stays, the second closes
        screen.Console.Input.PushKey(ConsoleKey.Enter);
        screen.Console.Input.PushKey(ConsoleKey.Escape);

        frame = screen.Show();

        Assert.Equal("3 rows", frame[1]);
        Assert.False(screen.View.HasFilter);
    }

    [Fact]
    public void Filter_BackspaceRemovesALetter_AndASpaceCanBeTyped()
    {
        var screen = new Screen();

        screen.Console.Input.PushText("/flx");
        screen.Console.Input.PushKey(ConsoleKey.Backspace);
        screen.Console.Input.PushText("an 12");

        var frame = screen.Show();

        Assert.Equal("flan 12", screen.View.Filter);
        Assert.Equal(">  12 Flange", frame[3]);
    }

    [Fact]
    public void Filter_MatchingNothing_SaysSo()
    {
        var screen = new Screen();

        screen.Console.Input.PushText("/zzz");

        var frame = screen.Show();

        Assert.Contains("No rows match", frame[3]);
    }

    [Fact]
    public void Filter_LettersThatAreKeysElsewhere_AreJustLetters()
    {
        // arrange -- 's' sorts, 'q' closes and 'o' opens, except while typing a filter
        var screen = new Screen();

        screen.Console.Input.PushText("/sqo");

        screen.Show();

        Assert.Equal("sqo", screen.View.Filter);
        Assert.Null(screen.View.SortColumn);
        Assert.Empty(screen.Opened);
    }

    [Fact]
    public void Enter_ShowsEveryColumnOfTheRow_AndEscapeGoesBackToTheList()
    {
        // arrange
        var screen = new Screen();

        screen.Console.Input.PushKey(ConsoleKey.DownArrow);
        screen.Console.Input.PushKey(ConsoleKey.Enter);

        // act
        var frame = screen.Show();

        // assert -- the hidden column is here
        Assert.Equal("Row 2 of 3", frame[1]);
        Assert.Equal("Id:   12", frame[3]);
        Assert.Equal("Name: Flange", frame[4]);
        Assert.Equal("Url:  https://example.com/12", frame[5]);

        // up and down look at the neighbouring rows without leaving the detail
        screen.Console.Input.PushKey(ConsoleKey.DownArrow);

        Assert.Equal("Name: Grommet", screen.Show()[4]);

        screen.Console.Input.PushKey(ConsoleKey.Escape);

        Assert.Equal("   Id Name", screen.Show()[2]);
    }

    [Fact]
    public void Detail_WrapsAValueTooLongForTheWindow()
    {
        // arrange
        var table = new CommandTable();

        table.AddColumn("Note");
        table.AddRow(new string('a', 30) + new string('b', 30));

        var screen = new Screen(table, GetConsole(width: 40, height: 12));

        screen.Console.Input.PushKey(ConsoleKey.Enter);

        // act
        var frame = screen.Show();

        // assert -- thirty nine columns to draw in, six of them the label
        Assert.Equal("Note: " + new string('a', 30) + "bbb", frame[3]);
        Assert.Equal("      " + new string('b', 27), frame[4]);
    }

    [Fact]
    public void C_CopiesTheKey_AndCapitalC_CopiesTheRow()
    {
        var screen = new Screen();

        screen.Console.Input.PushKey(ConsoleKey.End);
        screen.Console.Input.PushText("c");

        var frame = screen.Show();

        Assert.Equal("Copied: 104", frame[10]);

        screen.Console.Input.PushText("C");
        screen.Show();

        Assert.Equal(
            new[] { "104", "104\tGrommet\thttps://example.com/104" }, screen.Copied);
    }

    [Fact]
    public void O_OpensTheRowsLink()
    {
        var screen = new Screen();

        screen.Console.Input.PushKey(ConsoleKey.DownArrow);
        screen.Console.Input.PushText("o");

        var frame = screen.Show();

        Assert.Equal(new[] { "https://example.com/12" }, screen.Opened);
        Assert.Equal("Opened https://example.com/12", frame[10]);
    }

    [Fact]
    public void O_WithNoLinkColumn_SaysSoAndTheKeyIsNotOffered()
    {
        var table = new CommandTable();

        table.AddColumn("A");
        table.AddRow("https://example.com/looks-like-one");

        var screen = new Screen(table);

        screen.Console.Input.PushText("o");

        var frame = screen.Show();

        Assert.Empty(screen.Opened);
        Assert.Equal("These rows have no link to open.", frame[10]);
        Assert.DoesNotContain("o open", frame[11]);
    }

    [Fact]
    public void AMessageLastsUntilTheNextKey()
    {
        var screen = new Screen();

        screen.Console.Input.PushText("c");
        screen.Console.Input.PushKey(ConsoleKey.DownArrow);

        Assert.Equal(string.Empty, screen.Show()[10]);
    }

    [Fact]
    public void QuestionMark_ShowsTheKeys_AndAnyKeyGoesBack()
    {
        var screen = new Screen();

        screen.Console.Input.PushText("?");

        var frame = screen.Show();

        Assert.Equal("Keys", frame[0]);
        Assert.Contains(frame, x => x.Contains("filter"));

        screen.Console.Input.PushText("s");

        Assert.Equal("Widgets", screen.Show()[0]);

        // the key that left the help did not also sort
        Assert.Null(screen.View.SortColumn);
    }

    [Fact]
    public void Q_ClosesTheScreen()
    {
        var screen = new Screen();

        screen.Console.Input.PushText("q");
        screen.Console.Input.PushKey(ConsoleKey.DownArrow);

        screen.Show();

        // the key after the one that closed it was never read
        Assert.Equal(0, screen.View.SelectedIndex);
    }

    [Fact]
    public void ScrollsWhenThereAreMoreRowsThanFit()
    {
        // arrange -- twelve lines, five of them chrome, leaves seven rows
        var table = new CommandTable();

        table.AddColumn("N");

        for (var index = 1; index <= 30; index++)
        {
            table.AddRow(index);
        }

        var screen = new Screen(table);

        screen.Console.Input.PushKey(ConsoleKey.PageDown);
        screen.Console.Input.PushKey(ConsoleKey.DownArrow);

        // act
        var frame = screen.Show();

        // assert
        Assert.Equal(12, frame.Count);
        Assert.Equal("  3", frame[3]);
        Assert.Equal("> 9", frame[9]);
    }

    [Fact]
    public void ANarrowWindow_SqueezesTheWidestColumnAndKeepsTheKey()
    {
        // arrange
        var table = new CommandTable();

        table.AddColumn("Id").AsKey();
        table.AddColumn("Title");
        table.AddColumn("State");

        table.AddRow("WI-1234", new string('x', 60), "Active");

        var screen = new Screen(table, GetConsole(width: 41, height: 12));

        screen.Console.Input.PushKey(ConsoleKey.Escape);

        // act
        var frame = screen.Show();

        // assert -- forty columns to draw in
        Assert.Equal("> WI-1234 " + new string('x', 22) + "… Active", frame[3]);
        Assert.All(frame, x => Assert.True(x.Length <= 40));
    }

    [Fact]
    public void ANarrowWindow_LeavesHintsOutRatherThanCuttingTheLineOff()
    {
        // arrange -- how to get help and how to get out are the two that must survive
        var screen = new Screen(console: GetConsole(width: 50, height: 12));

        screen.Console.Input.PushKey(ConsoleKey.Escape);

        // act
        var keys = screen.Show()[11];

        // assert
        Assert.Equal("up/down move  enter detail  ? keys  esc back", keys);
    }

    [Fact]
    public void NotInteractive_ReturnsWithoutDrawingOrWaiting()
    {
        var console = new TestConsole();

        var subject = new ResultTableScreen(console, new TuiResultTable(GetTable()));

        subject.Show(TestContext.Current.CancellationToken);

        Assert.Empty(subject.LastFrame);
        Assert.Equal(string.Empty, console.Output);
    }

    [Fact]
    public void Offer_EnterOpensTheTable_AndEscapeGoesBack()
    {
        // arrange -- enter opens it, q closes it, and the offer is made again
        var console = GetConsole();

        console.Input.PushKey(ConsoleKey.Enter);
        console.Input.PushText("q");
        console.Input.PushKey(ConsoleKey.Escape);

        // act
        ResultTableScreen.Offer(
            console, new[] { GetTable() }, TestContext.Current.CancellationToken);

        // assert
        Assert.Contains("look through Widgets (3 rows)", console.Output);
        Assert.Contains("Sprocket", console.Output);
    }

    [Fact]
    public void Offer_NoTables_AsksNothing()
    {
        var console = GetConsole();

        ResultTableScreen.Offer(
            console, Array.Empty<CommandTable>(), TestContext.Current.CancellationToken);

        Assert.Equal(string.Empty, console.Output);
    }
}
