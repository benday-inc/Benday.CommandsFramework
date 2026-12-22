using Benday.CommandsFramework;
using Benday.CommandsFramework.DataFormatting;

namespace Benday.CommandsFramework.Samples;

/// <summary>
/// Sample command demonstrating a result that is rows. On a console the table prints as text,
/// the same as if it had been written a line at a time; anything that can do more with rows
/// than print them is handed the rows.
/// </summary>
[Command(Name = ApplicationConstants.CommandName_Table,
    Description = "Sample command demonstrating a result written as a table.")]
public class SampleTableCommand : Command
{
    public const string ArgumentName_UseFormatter = "useformatter";

    public SampleTableCommand(
        CommandExecutionInfo info, ITextOutputProvider outputProvider) : base(info, outputProvider)
    {
    }

    public override ArgumentCollection GetArguments()
    {
        var args = new ArgumentCollection();

        args.AddBoolean(ArgumentName_UseFormatter)
            .AsNotRequired()
            .AllowEmptyValue()
            .WithDescription("Build the table with a TableFormatter, the way older commands do");

        return args;
    }

    private sealed record Widget(int Id, string Name, DateTime Made, string Url);

    private static readonly Widget[] Widgets =
    [
        new(7, "Sprocket", new DateTime(2026, 3, 14), "https://example.com/widgets/7"),
        new(12, "Flange", new DateTime(2025, 11, 2), "https://example.com/widgets/12"),
        new(104, "Grommet", new DateTime(2026, 1, 30), "https://example.com/widgets/104")
    ];

    protected override Task OnExecute(CancellationToken cancellationToken)
    {
        WriteLine("Widgets:");

        if (Arguments.GetBooleanValue(ArgumentName_UseFormatter) == true)
        {
            var formatter = new TableFormatter();

            formatter.AddColumn("Id");
            formatter.AddColumn("Widget Name");

            foreach (var widget in Widgets)
            {
                formatter.AddData(widget.Id.ToString(), widget.Name);
            }

            // was: WriteLine(formatter.FormatTable());
            WriteTable(formatter, "Widgets");
        }
        else
        {
            WriteTable(CommandTable.From(Widgets, "Widgets")
                .Column("Id", x => x.Id).AsKey().AlignRight()
                .Column("Widget Name", x => x.Name)
                .Column("Made", x => x.Made).WithFormat("yyyy-MM-dd")
                .Column("Url", x => x.Url).AsLink().Hidden());
        }

        return Task.CompletedTask;
    }
}
