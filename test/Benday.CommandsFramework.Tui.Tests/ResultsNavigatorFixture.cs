using Benday.CommandsFramework;
using Benday.CommandsFramework.Samples;
using Benday.CommandsFramework.Tui.Model;
using Benday.CommandsFramework.Tui.Screens;

using Spectre.Console.Testing;

namespace Benday.CommandsFramework.Tui.Tests;

/// <summary>
/// Tests moving between tables: from a list, to a command run on one of its rows, and back.
/// Real commands are run, against Spectre's TestConsole, with keys queued up beforehand.
/// </summary>
public class ResultsNavigatorFixture
{
    private sealed class Harness : IDisposable
    {
        public Harness(params string[] typed)
        {
            Options = new DefaultProgramOptions
            {
                ApplicationName = "Sample Tool",
                OutputProvider = new StringBuilderTextOutputProvider(),
                UsesConfiguration = false,
                ArgumentSyntax = ArgumentSyntax.Posix
            };

            Console = new TestConsole();
            Console.Profile.Width = 120;
            Console.Profile.Height = 20;
            Console.Interactive();

            var assembly = typeof(SampleCommand1).Assembly;

            Session = TuiSession.Create(Options, assembly);
            Runner = new TuiCommandRunner(Options, assembly);

            Form = TuiCommandForm.Open(
                Options,
                assembly,
                new TuiCommandBrowser(Session).AllCommands.Single(
                    x => x.PathAsString == ApplicationConstants.CommandName_Parts));

            for (var index = 0; index + 1 < typed.Length; index += 2)
            {
                Form.FindField(typed[index])!.TrySetValue(typed[index + 1]);
            }

            Navigator = new ResultsNavigator(Console, Session, Runner)
            {
                Copy = _ => true,
                Open = _ => true
            };
        }

        public DefaultProgramOptions Options { get; }
        public TestConsole Console { get; }
        public TuiSession Session { get; }
        public TuiCommandRunner Runner { get; }
        public TuiCommandForm Form { get; }
        public ResultsNavigator Navigator { get; }

        /// <summary>
        /// Runs the parts command and looks through what it wrote, pressing the keys that
        /// were queued. Everything that reached the screen comes back.
        /// </summary>
        public async Task<string> BrowseAsync(bool askFirst = false)
        {
            var token = TestContext.Current.CancellationToken;

            var result = await new CommandRunScreen(Console, Runner).ShowAsync(Form, token);

            await Navigator.BrowseAsync(Form, result, askFirst, token);

            return Console.Output;
        }

        public void Dispose() => Form.Dispose();
    }

    private static int Count(string text, string value)
    {
        var count = 0;

        for (var index = text.IndexOf(value, StringComparison.Ordinal);
             index >= 0;
             index = text.IndexOf(value, index + value.Length, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }

    [Fact]
    public async Task Enter_RunsTheRowsFirstAction_WithTheRowsValueAndWhatWasCarried()
    {
        // arrange -- down to part 12, enter to show it, enter to come back, esc to leave
        using var harness = new Harness("warehouse", "east");

        harness.Console.Input.PushKey(ConsoleKey.DownArrow);
        harness.Console.Input.PushKey(ConsoleKey.Enter);
        harness.Console.Input.PushKey(ConsoleKey.Enter);
        harness.Console.Input.PushKey(ConsoleKey.Escape);

        // act
        var output = await harness.BrowseAsync();

        // assert -- the command line shown is the one that ran
        Assert.Contains("part-show --id 12 --warehouse east", output);
        Assert.Contains("Part 12 is a Flange and is Retired.", output);
        Assert.Contains("Looked in east.", output);
        Assert.Contains("Press enter to go back to the list.", output);
    }

    [Fact]
    public async Task ComingBack_ShowsTheListAsItWasLeft_WithoutRunningItAgain()
    {
        // arrange
        using var harness = new Harness();

        SamplePartsCommand.RunCount = 0;

        harness.Console.Input.PushText("/gro");
        harness.Console.Input.PushKey(ConsoleKey.Enter);
        harness.Console.Input.PushKey(ConsoleKey.Enter);
        harness.Console.Input.PushKey(ConsoleKey.Enter);

        // act -- the keys run out back on the list, which closes it
        var output = await harness.BrowseAsync();

        // assert -- the filter is still on in the last thing drawn
        Assert.Equal(1, SamplePartsCommand.RunCount);
        Assert.Contains("part-show --id 104", output);

        var last = output.Substring(output.LastIndexOf("Parts", StringComparison.Ordinal));

        Assert.Contains("1 of 3 rows matching 'gro'", last);
    }

    [Fact]
    public async Task AnActionThatWritesATable_OpensThatTable_AndEscapeComesBack()
    {
        // arrange -- a for the actions, down to History, enter to run it. Then esc out of
        // the history and esc out of the parts.
        using var harness = new Harness();

        harness.Console.Input.PushText("a");
        harness.Console.Input.PushKey(ConsoleKey.DownArrow);
        harness.Console.Input.PushKey(ConsoleKey.Enter);
        harness.Console.Input.PushKey(ConsoleKey.Escape);
        harness.Console.Input.PushKey(ConsoleKey.Escape);

        // act
        var output = await harness.BrowseAsync();

        // assert -- shown without being asked, because the table is what was asked for
        Assert.Contains("part-history --id 7", output);
        Assert.Contains("History of part 7", output);
        Assert.Contains("First made", output);
        Assert.DoesNotContain("Press enter to look through", output);
        Assert.DoesNotContain("Press enter to go back to the list.", output);
    }

    [Fact]
    public async Task TheActionList_ShowsWhatCanBeRunOnTheRow()
    {
        using var harness = new Harness();

        harness.Console.Input.PushText("a");

        var output = await harness.BrowseAsync();

        Assert.Contains("Show  (part-show)", output);
        Assert.Contains("History  (part-history)", output);
        Assert.Contains("Retire  (part-retire)", output);
        Assert.Contains("e its form first", output);
    }

    [Fact]
    public async Task AnActionMissingARequiredValue_OpensItsFormInsteadOfRunning()
    {
        // arrange -- Retire needs a reason, which no row has. The form is a list prompt,
        // and esc leaves it.
        using var harness = new Harness();

        harness.Console.Input.PushText("a");
        harness.Console.Input.PushKey(ConsoleKey.DownArrow);
        harness.Console.Input.PushKey(ConsoleKey.DownArrow);
        harness.Console.Input.PushKey(ConsoleKey.Enter);
        harness.Console.Input.PushKey(ConsoleKey.Escape);
        harness.Console.Input.PushKey(ConsoleKey.Escape);

        // act
        var output = await harness.BrowseAsync();

        // assert -- the form is showing with the row's id filled in, and nothing ran
        Assert.Contains("part-retire", output);
        Assert.Contains("reason", output);
        Assert.Contains("part-retire --id 7", output);
        Assert.DoesNotContain("Retired part", output);
    }

    [Fact]
    public async Task E_StopsAtTheFormEvenWhenTheCommandCouldRun()
    {
        using var harness = new Harness();

        harness.Console.Input.PushText("e");
        harness.Console.Input.PushKey(ConsoleKey.Escape);
        harness.Console.Input.PushKey(ConsoleKey.Escape);

        var output = await harness.BrowseAsync();

        Assert.Contains("Shows one part.", output);
        Assert.DoesNotContain("Part 7 is a Sprocket", output);
    }

    [Fact]
    public async Task R_RunsTheCommandAgain_AndKeepsTheFilter()
    {
        // arrange
        using var harness = new Harness();

        SamplePartsCommand.RunCount = 0;

        harness.Console.Input.PushText("/fla");
        harness.Console.Input.PushKey(ConsoleKey.Enter);
        harness.Console.Input.PushText("r");

        // act
        var output = await harness.BrowseAsync();

        // assert
        Assert.Equal(2, SamplePartsCommand.RunCount);

        var last = output.Substring(output.LastIndexOf("Parts", StringComparison.Ordinal));

        Assert.Contains("1 of 3 rows matching 'fla'", last);
        Assert.Contains("r refresh", last);
    }

    [Fact]
    public async Task AfterARunFromAForm_TheTableIsOfferedRatherThanOpened()
    {
        // arrange -- esc at the offer goes back to the form
        using var harness = new Harness();

        harness.Console.Input.PushKey(ConsoleKey.Escape);

        // act
        var output = await harness.BrowseAsync(askFirst: true);

        // assert
        Assert.Equal(1, Count(output, "Press enter to look through Parts (3 rows)"));
        Assert.DoesNotContain("up/down move", output);
    }

    [Fact]
    public async Task ARowOfTheSecondTable_RunsItsOwnAction()
    {
        // arrange -- two tables, so one is chosen: enter at the offer, down to Warehouses,
        // enter to pick it. Then enter on 'east' runs the parts command for that warehouse,
        // which writes one table and so opens it. Esc out of that, esc out of Warehouses,
        // esc at the offer.
        using var harness = new Harness("summary", "true");

        harness.Console.Input.PushKey(ConsoleKey.Enter);
        harness.Console.Input.PushKey(ConsoleKey.DownArrow);
        harness.Console.Input.PushKey(ConsoleKey.Enter);
        harness.Console.Input.PushKey(ConsoleKey.Enter);
        harness.Console.Input.PushKey(ConsoleKey.Escape);
        harness.Console.Input.PushKey(ConsoleKey.Escape);
        harness.Console.Input.PushKey(ConsoleKey.Escape);

        // act
        var output = await harness.BrowseAsync();

        // assert
        Assert.Contains("Press enter to look through 2 tables", output);
        Assert.Contains("parts --warehouse east", output);
        Assert.Contains("Parts in east:", output);
    }

    [Fact]
    public async Task NotInteractive_DoesNothing()
    {
        using var harness = new Harness();

        harness.Console.Profile.Capabilities.Interactive = false;

        var output = await harness.BrowseAsync();

        Assert.DoesNotContain("up/down move", output);
    }
}
