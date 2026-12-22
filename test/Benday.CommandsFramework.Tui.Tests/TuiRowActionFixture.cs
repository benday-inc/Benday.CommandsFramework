using Benday.CommandsFramework;
using Benday.CommandsFramework.DataFormatting;
using Benday.CommandsFramework.Samples;
using Benday.CommandsFramework.Tui.Model;

namespace Benday.CommandsFramework.Tui.Tests;

/// <summary>
/// Tests what can be done with a row: which of a command's actions apply to it, and what
/// the row's values make of their arguments.
/// </summary>
public class TuiRowActionFixture
{
    private static DefaultProgramOptions GetOptions()
    {
        return new DefaultProgramOptions
        {
            ApplicationName = "Sample Tool",
            OutputProvider = new StringBuilderTextOutputProvider(),
            UsesConfiguration = false,
            ArgumentSyntax = ArgumentSyntax.Posix
        };
    }

    private static TuiSession GetSession(ICommandProgramOptions? options = null)
    {
        return TuiSession.Create(options ?? GetOptions(), typeof(SampleCommand1).Assembly);
    }

    private static TuiRowActionSource GetSource(
        TuiSession session, IReadOnlyDictionary<string, string>? carried = null)
    {
        return new TuiRowActionSource(
            session.Registry,
            session.Registry.Find(ApplicationConstants.CommandName_Parts)!,
            carried);
    }

    private static CommandTable GetParts()
    {
        var table = new CommandTable("Parts");

        table.AddColumn("Id").AsKey();
        table.AddColumn("Name");
        table.AddColumn("State");

        table.AddRow(7, "Sprocket", "Active");
        table.AddRow(12, "Flange", "Retired");

        return table;
    }

    [Fact]
    public void ARow_GetsTheActionsDeclaredForItsTable_WithItsValuesFilledIn()
    {
        // arrange
        var table = GetParts();

        // act
        var actions = GetSource(GetSession()).GetActions(table, table.Rows[0]);

        // assert -- 'Stock' belongs to another table and is not here
        Assert.Equal(new[] { "Show", "History", "Retire" }, actions.Select(x => x.Name));
        Assert.All(actions, x => Assert.True(x.IsAvailable));

        var show = actions[0];

        Assert.Equal(ApplicationConstants.CommandName_PartShow, show.Command!.PathAsString);
        Assert.Equal("7", show.PresetArguments["id"]);
    }

    [Fact]
    public void AnActionWhoseConditionTheRowDoesNotMeet_IsNotOffered()
    {
        // arrange -- retiring a part that is already retired is not something to offer and
        // then refuse
        var table = GetParts();

        // act
        var actions = GetSource(GetSession()).GetActions(table, table.Rows[1]);

        // assert
        Assert.Equal(new[] { "Show", "History" }, actions.Select(x => x.Name));
    }

    [Fact]
    public void ACondition_IgnoresCaseAndSurroundingSpace()
    {
        var table = GetParts();

        table.AddRow(99, "Washer", "  retired ");

        var actions = GetSource(GetSession()).GetActions(table, table.Rows[2]);

        Assert.DoesNotContain(actions, x => x.Name == "Retire");
    }

    [Fact]
    public void AnActionForAnotherTable_IsOfferedOnThatTable()
    {
        // arrange
        var table = new CommandTable("Warehouses");

        table.AddColumn("Name");
        table.AddRow("east");

        var source = GetSource(GetSession());

        // act
        var action = Assert.Single(source.GetActions(table, table.Rows[0]));

        // assert
        Assert.Equal("Stock", action.Name);
        Assert.Equal("east", action.PresetArguments["warehouse"]);
        Assert.True(source.HasActionsFor(table));
        Assert.False(source.HasActionsFor(new CommandTable("Something else")));
    }

    [Fact]
    public void WhatWasTypedForTheFirstCommand_IsCarriedToTheNext_AndTheActionWins()
    {
        // arrange
        var table = GetParts();

        var carried = new Dictionary<string, string>
        {
            ["warehouse"] = "east",
            ["ID"] = "from the first command"
        };

        // act
        var show = GetSource(GetSession(), carried).GetActions(table, table.Rows[0])[0];

        // assert
        Assert.Equal("east", show.PresetArguments["warehouse"]);
        Assert.Equal("7", show.PresetArguments["id"]);
        Assert.Equal(2, show.PresetArguments.Count);
    }

    [Fact]
    public void FromForm_CarriesOnlyWhatIsOnTheCommandLine()
    {
        // arrange
        var options = GetOptions();
        var session = GetSession(options);
        var browser = new TuiCommandBrowser(session);

        using var form = TuiCommandForm.Open(
            options,
            typeof(SampleCommand1).Assembly,
            browser.AllCommands.Single(
                x => x.PathAsString == ApplicationConstants.CommandName_Parts));

        form.FindField("warehouse")!.TrySetValue("east");

        var table = GetParts();

        // act
        var show = TuiRowActionSource.FromForm(session, form)
            .GetActions(table, table.Rows[0])[0];

        // assert -- 'summary' was left alone, so there is nothing of it to carry
        Assert.Equal("east", show.PresetArguments["warehouse"]);
        Assert.False(show.PresetArguments.ContainsKey("summary"));
    }

    [Fact]
    public void AnActionNamingAColumnTheTableDoesNotHave_IsListedAndSaysWhy()
    {
        // arrange -- a mistake in the tool, which hiding the action would hide
        var table = new CommandTable("Parts");

        table.AddColumn("Name");
        table.AddRow("Sprocket");

        // act
        var actions = GetSource(GetSession()).GetActions(table, table.Rows[0]);

        // assert -- 'Retire' is kept too: its condition cannot be checked either way
        Assert.Equal(new[] { "Show", "History", "Retire" }, actions.Select(x => x.Name));
        Assert.All(actions, x => Assert.False(x.IsAvailable));
        Assert.Equal("The table has no column 'Id'.", actions[0].UnavailableReason);
        Assert.Equal("The table has no columns 'State', 'Id'.", actions[2].UnavailableReason);
    }

    [Fact]
    public void ResultTable_OffersTheFirstActionThatCanBeRun()
    {
        // arrange
        var view = new TuiResultTable(GetParts()) { Actions = GetSource(GetSession()) };

        // act, assert
        Assert.True(view.HasActions);
        Assert.Equal("Show", view.GetDefaultAction()!.Name);
        Assert.Equal(3, view.GetSelectedActions().Count);

        view.Move(1);

        Assert.Equal("12", view.GetDefaultAction()!.PresetArguments["id"]);
        Assert.Equal(2, view.GetSelectedActions().Count);
    }

    [Fact]
    public void ResultTable_WithNoActionSource_HasNothingToRun()
    {
        var view = new TuiResultTable(GetParts());

        Assert.False(view.HasActions);
        Assert.Null(view.GetDefaultAction());
        Assert.Empty(view.GetSelectedActions());
    }

    [Fact]
    public void CopyViewFrom_KeepsTheFilterSortAndSelectedRow()
    {
        // arrange
        var before = new TuiResultTable(GetParts());

        before.SortBy(before.Columns[1], descending: true);
        before.SetFilter("e");
        before.Move(1);

        Assert.Equal("12", before.SelectedRow!.KeyText);

        // the same table fetched again, with a row added in front
        var fresh = new CommandTable("Parts");

        fresh.AddColumn("Id").AsKey();
        fresh.AddColumn("Name");
        fresh.AddColumn("State");

        fresh.AddRow(500, "Washer", "Active");
        fresh.AddRow(7, "Sprocket", "Active");
        fresh.AddRow(12, "Flange", "Retired");

        var after = new TuiResultTable(fresh);

        // act
        after.CopyViewFrom(before);

        // assert
        Assert.Equal("e", after.Filter);
        Assert.Equal("Name", after.SortColumn!.Name);
        Assert.True(after.IsSortDescending);
        Assert.Equal(new[] { "Washer", "Sprocket", "Flange" }, after.Rows.Select(x => x.GetText("name")));
        Assert.Equal("12", after.SelectedRow!.KeyText);
    }
}
