using Benday.CommandsFramework.DataFormatting;
using Benday.CommandsFramework.Tui.Model;

using Spectre.Console;

namespace Benday.CommandsFramework.Tui.Screens;

/// <summary>
/// Moves between the tables commands write: from a list, to what a command run on one of its
/// rows wrote, and back.
/// </summary>
/// <remarks>
/// Going from a list to a row's command and on to that command's own list is a stack, and
/// the stack is the call stack: each level is a call to BrowseAsync that is still waiting.
/// Coming back therefore shows the earlier table exactly as it was left -- filter, sort and
/// selection -- without running anything again, because it never went away.
///
/// Running happens on the ordinary screen and looking happens on the alternate one. A run
/// writes a transcript that has to be there to scroll back through afterwards.
/// </remarks>
internal sealed class ResultsNavigator
{
    private readonly IAnsiConsole _Console;
    private readonly TuiSession _Session;
    private readonly TuiCommandRunner _Runner;

    public ResultsNavigator(IAnsiConsole console, TuiSession session, TuiCommandRunner runner)
    {
        _Console = console;
        _Session = session;
        _Runner = runner;
    }

    /// <summary>
    /// Injectable so a test can stand in for the clipboard and the browser.
    /// </summary>
    internal Func<string, bool>? Copy { get; set; }

    internal Func<string, bool>? Open { get; set; }

    /// <summary>
    /// Shows the tables a run wrote, for as long as they are being looked through.
    /// </summary>
    /// <param name="form">The form the command was run from</param>
    /// <param name="result">What the run produced</param>
    /// <param name="askFirst">Whether to ask before opening a table. After a run started
    /// from a form the transcript is what was asked for, so the table is offered. After a
    /// run started from a row the table is what was asked for, so it is shown.</param>
    /// <param name="cancellationToken">Closes the interface</param>
    public async Task BrowseAsync(
        TuiCommandForm form,
        TuiRunResult result,
        bool askFirst,
        CancellationToken cancellationToken)
    {
        if (_Console.Profile.Capabilities.Interactive == false)
        {
            return;
        }

        while (result.Tables.Count > 0 && cancellationToken.IsCancellationRequested == false)
        {
            var table = askFirst == true || result.Tables.Count > 1
                ? ResultTableScreen.AskToBrowse(_Console, result.Tables, cancellationToken)
                : result.Tables[0];

            if (table is null)
            {
                return;
            }

            result = await BrowseTableAsync(form, result, table, cancellationToken);

            if (askFirst == false && result.Tables.Count <= 1)
            {
                return;
            }
        }
    }

    /// <summary>
    /// Shows one table until it is closed, doing what is asked for along the way.
    /// </summary>
    /// <returns>The result the table now belongs to, which is a new one after a refresh</returns>
    private async Task<TuiRunResult> BrowseTableAsync(
        TuiCommandForm form,
        TuiRunResult result,
        CommandTable table,
        CancellationToken cancellationToken)
    {
        var view = CreateView(form, table);
        var screen = CreateScreen(view);

        while (cancellationToken.IsCancellationRequested == false)
        {
            var outcome = screen.Show(cancellationToken);

            if (outcome.Action is not null)
            {
                await RunActionAsync(outcome.Action, outcome.OpenFormFirst, cancellationToken);

                continue;
            }

            if (outcome.IsRefresh == false)
            {
                break;
            }

            var index = IndexOf(result.Tables, view.Table);

            var again = await new CommandRunScreen(_Console, _Runner)
                .ShowAsync(form, cancellationToken);

            var fresh = FindSameTable(again, view.Table, index);

            if (fresh is null)
            {
                // it failed, or wrote something else this time. What was there is still
                // there to go back to.
                ResultTableScreen.WaitForEnter(
                    _Console,
                    "That did not write the table again. Press enter to go back to the one " +
                    "there was.",
                    cancellationToken);

                continue;
            }

            var freshView = CreateView(form, fresh);

            freshView.CopyViewFrom(view);

            result = again;
            view = freshView;
            screen = CreateScreen(view);
        }

        return result;
    }

    private TuiResultTable CreateView(TuiCommandForm form, CommandTable table)
    {
        return new TuiResultTable(table)
        {
            Actions = TuiRowActionSource.FromForm(_Session, form)
        };
    }

    private ResultTableScreen CreateScreen(TuiResultTable view)
    {
        return new ResultTableScreen(_Console, view, Copy, Open, canRefresh: true);
    }

    private static int IndexOf(IReadOnlyList<CommandTable> tables, CommandTable table)
    {
        for (var index = 0; index < tables.Count; index++)
        {
            if (ReferenceEquals(tables[index], table) == true)
            {
                return index;
            }
        }

        return -1;
    }

    /// <summary>
    /// The table in a new result that is the one being looked at: the one with its name
    /// when it has one that is not shared, and otherwise the one in its place.
    /// </summary>
    private static CommandTable? FindSameTable(TuiRunResult result, CommandTable old, int index)
    {
        if (string.IsNullOrWhiteSpace(old.Name) == false)
        {
            var named = result.Tables
                .Where(x => string.Equals(x.Name, old.Name, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (named.Count == 1)
            {
                return named[0];
            }
        }

        return index >= 0 && index < result.Tables.Count ? result.Tables[index] : null;
    }

    /// <summary>
    /// Runs a command on a row, and comes back when it and anything it led to is done with.
    /// </summary>
    /// <remarks>
    /// When the row and what was carried over are enough for the command to run, it runs.
    /// When they are not, its form opens with what there is filled in and what is missing
    /// showing, which is more use than a refusal. The form runs it from there, and offers
    /// its results itself.
    /// </remarks>
    private async Task RunActionAsync(
        TuiRowAction action, bool openFormFirst, CancellationToken cancellationToken)
    {
        try
        {
            using var form = TuiCommandForm.Open(
                _Session.Options,
                _Session.CommandsAssembly,
                action.Command!,
                action.PresetArguments);

            if (openFormFirst == true || form.IsValid() == false)
            {
                await new CommandFormScreen(_Console, form, _Runner, _Session)
                    .ShowAsync(cancellationToken);

                return;
            }

            var result = await new CommandRunScreen(_Console, _Runner)
                .ShowAsync(form, cancellationToken);

            if (result.IsSuccess == true && result.Tables.Count > 0)
            {
                await BrowseAsync(form, result, askFirst: false, cancellationToken);

                return;
            }

            ResultTableScreen.WaitForEnter(
                _Console, "Press enter to go back to the list.", cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            // one command that cannot be created is not a reason to lose the list
            _Console.MarkupLine(
                $"[red]'{Markup.Escape(action.Command?.PathAsString ?? action.Name)}' could " +
                $"not be opened: {Markup.Escape(ex.Message)}[/]");

            ResultTableScreen.WaitForEnter(
                _Console, "Press enter to go back to the list.", cancellationToken);
        }
    }
}
