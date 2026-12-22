using Benday.CommandsFramework;
using Benday.CommandsFramework.DataFormatting;

namespace Benday.CommandsFramework.Samples;

/// <summary>
/// Sample commands demonstrating row actions: a command that lists things, and the commands
/// that do something with one of them, joined up so that something showing the list can
/// offer the others on a row.
/// </summary>
internal static class SampleParts
{
    public sealed record Part(int Id, string Name, string State);

    public static readonly Part[] All =
    [
        new(7, "Sprocket", "Active"),
        new(12, "Flange", "Retired"),
        new(104, "Grommet", "Active")
    ];
}

[Command(Name = ApplicationConstants.CommandName_Parts,
    Category = "Parts",
    Description = "Lists the parts. Sample of a table with row actions.")]
[RowAction("Show", Command = ApplicationConstants.CommandName_PartShow,
    Arguments = ["id={Id}"], Table = "Parts")]
[RowAction("History", Command = ApplicationConstants.CommandName_PartHistory,
    Arguments = ["id={Id}"], Table = "Parts")]
[RowAction("Retire", Command = ApplicationConstants.CommandName_PartRetire,
    Arguments = ["id={Id}"], Table = "Parts", When = "State!=Retired")]
[RowAction("Stock", Command = ApplicationConstants.CommandName_Parts,
    Arguments = ["warehouse={Name}"], Table = "Warehouses")]
public class SamplePartsCommand : Command
{
    public SamplePartsCommand(
        CommandExecutionInfo info, ITextOutputProvider outputProvider) : base(info, outputProvider)
    {
    }

    public override ArgumentCollection GetArguments()
    {
        var args = new ArgumentCollection();

        args.AddString("warehouse")
            .AsNotRequired()
            .WithDescription("Which warehouse to look in");

        args.AddBoolean("summary")
            .AsNotRequired()
            .AllowEmptyValue()
            .WithDescription("Also list the warehouses");

        return args;
    }

    /// <summary>
    /// How many times this has run in this process, so a test can tell a table that was
    /// fetched again from one that was merely shown again.
    /// </summary>
    public static int RunCount { get; set; }

    protected override Task OnExecute(CancellationToken cancellationToken)
    {
        RunCount++;

        var warehouse = Arguments.GetStringValue("warehouse");

        if (string.IsNullOrEmpty(warehouse) == false)
        {
            WriteLine($"Parts in {warehouse}:");
        }

        WriteTable(CommandTable.From(SampleParts.All, "Parts")
            .Column("Id", x => x.Id).AsKey().AlignRight()
            .Column("Name", x => x.Name)
            .Column("State", x => x.State));

        if (Arguments.GetBooleanValue("summary") == true)
        {
            var warehouses = new CommandTable("Warehouses");

            warehouses.AddColumn("Name").AsKey();
            warehouses.AddColumn("Parts").AlignRight();

            warehouses.AddRow("east", 3);
            warehouses.AddRow("west", 3);

            WriteTable(warehouses);
        }

        return Task.CompletedTask;
    }
}

[Command(Name = ApplicationConstants.CommandName_PartShow,
    Category = "Parts",
    Description = "Shows one part.")]
public class SamplePartShowCommand : Command
{
    public SamplePartShowCommand(
        CommandExecutionInfo info, ITextOutputProvider outputProvider) : base(info, outputProvider)
    {
    }

    public override ArgumentCollection GetArguments()
    {
        var args = new ArgumentCollection();

        args.AddInt32("id").AsRequired().WithDescription("Which part");
        args.AddString("warehouse").AsNotRequired().WithDescription("Which warehouse to look in");

        return args;
    }

    protected override Task OnExecute(CancellationToken cancellationToken)
    {
        var id = Arguments.GetInt32Value("id");
        var part = SampleParts.All.FirstOrDefault(x => x.Id == id)
            ?? throw new KnownException($"There is no part {id}.");

        var warehouse = Arguments.GetStringValue("warehouse");

        WriteLine($"Part {part.Id} is a {part.Name} and is {part.State}.");

        if (string.IsNullOrEmpty(warehouse) == false)
        {
            WriteLine($"Looked in {warehouse}.");
        }

        return Task.CompletedTask;
    }
}

[Command(Name = ApplicationConstants.CommandName_PartHistory,
    Category = "Parts",
    Description = "Lists what has happened to one part.")]
public class SamplePartHistoryCommand : Command
{
    public SamplePartHistoryCommand(
        CommandExecutionInfo info, ITextOutputProvider outputProvider) : base(info, outputProvider)
    {
    }

    public override ArgumentCollection GetArguments()
    {
        var args = new ArgumentCollection();

        args.AddInt32("id").AsRequired().WithDescription("Which part");

        return args;
    }

    protected override Task OnExecute(CancellationToken cancellationToken)
    {
        var id = Arguments.GetInt32Value("id");

        var table = new CommandTable($"History of part {id}");

        table.AddColumn("When").WithFormat("yyyy-MM-dd");
        table.AddColumn("Event");

        table.AddRow(new DateTime(2025, 1, 10), "Designed");
        table.AddRow(new DateTime(2025, 6, 2), "First made");

        WriteTable(table);

        return Task.CompletedTask;
    }
}

[Command(Name = ApplicationConstants.CommandName_PartRetire,
    Category = "Parts",
    Description = "Retires one part.")]
public class SamplePartRetireCommand : Command
{
    public SamplePartRetireCommand(
        CommandExecutionInfo info, ITextOutputProvider outputProvider) : base(info, outputProvider)
    {
    }

    public override ArgumentCollection GetArguments()
    {
        var args = new ArgumentCollection();

        args.AddInt32("id").AsRequired().WithDescription("Which part");
        args.AddString("reason").AsRequired().WithDescription("Why it is being retired");

        return args;
    }

    protected override Task OnExecute(CancellationToken cancellationToken)
    {
        WriteLine(
            $"Retired part {Arguments.GetInt32Value("id")}: " +
            $"{Arguments.GetStringValue("reason")}.");

        return Task.CompletedTask;
    }
}
