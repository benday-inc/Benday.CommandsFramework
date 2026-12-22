using Benday.CommandsFramework.Samples;

namespace Benday.CommandsFramework.Tests;

/// <summary>
/// Tests the declaration that a row of one command's table can be handed to another command,
/// and the checks that catch a declaration that cannot work. An action that is wrong is
/// otherwise only found by someone selecting a row and pressing a key.
/// </summary>
public class RowActionFixture
{
    private static DefaultProgramOptions GetOptions()
    {
        return new DefaultProgramOptions
        {
            ApplicationName = "Test Sample Application",
            ConfigurationFolderName = "TestSampleApplication-Deleteable",
            OutputProvider = new StringBuilderTextOutputProvider(),
            UsesConfiguration = false
        };
    }

    private static CommandRegistry GetSampleRegistry()
    {
        return CommandRegistry.Build(GetOptions(), typeof(SampleCommand1).Assembly);
    }

    [Fact]
    public void Registration_CarriesTheActionsTheCommandDeclares()
    {
        // act
        var actions = GetSampleRegistry().Find(ApplicationConstants.CommandName_Parts)!.RowActions;

        // assert
        Assert.Equal(new[] { "Show", "History", "Retire", "Stock" }, actions.Select(x => x.Name));

        var show = actions[0];

        Assert.Equal(ApplicationConstants.CommandName_PartShow, show.CommandName);
        Assert.Equal("{Id}", show.Arguments["ID"]);
        Assert.False(show.HasCondition);
        Assert.True(show.AppliesToTable("parts"));
        Assert.False(show.AppliesToTable("Warehouses"));

        var retire = actions[2];

        Assert.True(retire.HasCondition);
        Assert.True(retire.IsConditionValid);
        Assert.True(retire.IsConditionNegated);
        Assert.Equal("State", retire.ConditionColumn);
        Assert.Equal("Retired", retire.ConditionValue);

        var stock = actions[3];

        Assert.True(stock.AppliesToTable("warehouses"));
        Assert.False(stock.AppliesToTable("Parts"));
        Assert.False(stock.AppliesToTable(""));
    }

    [Fact]
    public void ACommandWithNoActions_HasAnEmptyList()
    {
        Assert.Empty(GetSampleRegistry().Find(ApplicationConstants.CommandName_Table)!.RowActions);
    }

    [Fact]
    public void TheSamples_HaveNoRowActionProblems()
    {
        // arrange
        var options = GetOptions();
        var utility = new CommandAttributeUtility(options);

        // act, assert -- the two checks a tool's own unit test would make
        Assert.DoesNotContain(GetSampleRegistry().Problems, x => x.Contains("Row action"));

        Assert.DoesNotContain(
            utility.GetArgumentProblems(typeof(SampleCommand1).Assembly),
            x => x.Contains("Row action"));
    }

    [Theory]
    [InlineData("id={Id}", "Id")]
    [InlineData("{Org}/{ Project }", "Org,Project")]
    [InlineData("plain", "")]
    [InlineData("", "")]
    [InlineData("{}", "")]
    public void Placeholders_AreFound(string text, string expected)
    {
        Assert.Equal(expected, string.Join(",", RowActionInfo.GetPlaceholders(text)));
    }

    [Fact]
    public void Placeholders_AreFilledIn()
    {
        var values = new Dictionary<string, string> { ["Org"] = "contoso", ["Id"] = "7" };

        Assert.Equal(
            "contoso/items/7",
            RowActionInfo.ReplacePlaceholders("{Org}/items/{ Id }", x => values[x]));
    }

    [Fact]
    public void Arguments_AFlagHasNoValue_AndAValueCanHoldAnEqualsSign()
    {
        var info = RowActionCommands.GetAction<RowActionCommands.FlagAndEquals>();

        Assert.Equal(string.Empty, info.Arguments["verbose"]);
        Assert.Equal("State=Active", info.Arguments["wiql"]);
    }

    [Fact]
    public void Registry_ReportsAnActionThatRunsACommandThatDoesNotExist()
    {
        var registry = CommandRegistry.BuildFromTypes(
            [typeof(RowActionCommands.RunsNothing), typeof(RowActionCommands.Target)]);

        Assert.Contains(
            "Row action 'Show' on command 'ra-runs-nothing' runs 'no-such-command', " +
            "which is not a command.",
            registry.Problems);
    }

    [Fact]
    public void Registry_AcceptsAnActionThatRunsAnAliasOrAGroupedCommand()
    {
        var registry = CommandRegistry.BuildFromTypes(
            [typeof(RowActionCommands.RunsAliasAndGroup), typeof(RowActionCommands.Target)]);

        Assert.Empty(registry.Problems);
    }

    [Fact]
    public void Registry_ReportsEverythingElseThatCannotWork()
    {
        // act
        var registry = CommandRegistry.BuildFromTypes(
            [typeof(RowActionCommands.Broken), typeof(RowActionCommands.Target)]);

        // assert
        Assert.Contains(
            "Command 'ra-broken' has a row action with no name.", registry.Problems);

        Assert.Contains(
            "Row action 'NoCommand' on command 'ra-broken' does not say which command it runs.",
            registry.Problems);

        Assert.Contains(
            "Row action 'twice' on command 'ra-broken' is declared more than once.",
            registry.Problems);

        Assert.Contains(
            registry.Problems,
            x => x.StartsWith(
                "Row action 'BadWhen' on command 'ra-broken' has a condition that cannot be " +
                "read: 'State'."));
    }

    [Fact]
    public void Registry_TheSameNameOnDifferentTables_IsNotADuplicate()
    {
        var registry = CommandRegistry.BuildFromTypes(
            [typeof(RowActionCommands.SameNameTwoTables), typeof(RowActionCommands.Target)]);

        Assert.Empty(registry.Problems);
    }

    [Fact]
    public void ABrokenAction_DoesNotStopTheOtherCommandsRunning()
    {
        // it lands on Problems rather than throwing, like a bad alias
        var registry = CommandRegistry.BuildFromTypes(
            [typeof(RowActionCommands.Broken), typeof(RowActionCommands.Target)]);

        Assert.NotNull(registry.Find("ra-target"));
        Assert.NotNull(registry.Find("ra-broken"));
    }

    [Fact]
    public void ArgumentProblems_ReportAnArgumentTheTargetDoesNotDefine()
    {
        // arrange -- the registry is seeded so that only these two commands are looked at
        var assembly = typeof(RowActionFixture).Assembly;
        var options = GetOptions();

        options.CommandRegistry = CommandRegistry.BuildFromTypes(
            [typeof(RowActionCommands.WrongArgument), typeof(RowActionCommands.Target)],
            primaryAssembly: assembly);

        // act
        var problems = new CommandAttributeUtility(options).GetArgumentProblems(assembly);

        // assert -- 'id' and the alias 'n' are fine, 'identifier' is not
        Assert.Equal(
            new[]
            {
                "Row action 'Show' on command 'ra-wrong-argument' supplies 'identifier' to " +
                "'ra group target', which has no argument by that name."
            },
            problems);
    }
}

/// <summary>
/// Commands for the tests above. Internal and oddly named so they stay out of the way of
/// anything that scans this assembly.
/// </summary>
internal static class RowActionCommands
{
    public static RowActionInfo GetAction<T>()
    {
        return CommandRegistry.BuildFromTypes([typeof(T), typeof(Target)])
            .Registrations.Single(x => x.CommandType == typeof(T))
            .RowActions.Single();
    }

    internal abstract class Base : Command
    {
        protected Base(CommandExecutionInfo info, ITextOutputProvider outputProvider)
            : base(info, outputProvider) { }

        public override ArgumentCollection GetArguments() => new();

        protected override Task OnExecute(CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }

    [Command(Group = "ra group", Name = "target", Aliases = ["ra-target"])]
    [CommandAlias("ra-target-named", "name=from the alias", "id=1")]
    internal class Target : Base
    {
        public Target(CommandExecutionInfo info, ITextOutputProvider outputProvider)
            : base(info, outputProvider) { }

        public override ArgumentCollection GetArguments()
        {
            var args = new ArgumentCollection();

            args.AddInt32("id").AsRequired();
            args.AddString("name").AsNotRequired().WithAlias("n");

            return args;
        }
    }

    [Command(Name = "ra-runs-nothing")]
    [RowAction("Show", Command = "no-such-command")]
    internal class RunsNothing : Base
    {
        public RunsNothing(CommandExecutionInfo info, ITextOutputProvider outputProvider)
            : base(info, outputProvider) { }
    }

    [Command(Name = "ra-runs-alias-and-group")]
    [RowAction("ByAlias", Command = "RA-TARGET", Arguments = ["id={Id}"])]
    [RowAction("ByPath", Command = "ra group target", Arguments = ["id={Id}"])]
    internal class RunsAliasAndGroup : Base
    {
        public RunsAliasAndGroup(CommandExecutionInfo info, ITextOutputProvider outputProvider)
            : base(info, outputProvider) { }
    }

    [Command(Name = "ra-broken")]
    [RowAction("", Command = "ra-target")]
    [RowAction("NoCommand")]
    [RowAction("Twice", Command = "ra-target")]
    [RowAction("twice", Command = "ra-target")]
    [RowAction("BadWhen", Command = "ra-target", When = "State")]
    internal class Broken : Base
    {
        public Broken(CommandExecutionInfo info, ITextOutputProvider outputProvider)
            : base(info, outputProvider) { }
    }

    [Command(Name = "ra-same-name-two-tables")]
    [RowAction("Show", Command = "ra-target", Table = "One")]
    [RowAction("Show", Command = "ra-target", Table = "Two")]
    internal class SameNameTwoTables : Base
    {
        public SameNameTwoTables(CommandExecutionInfo info, ITextOutputProvider outputProvider)
            : base(info, outputProvider) { }
    }

    [Command(Name = "ra-wrong-argument")]
    [RowAction("Show", Command = "ra-target",
        Arguments = ["id={Id}", "n={Name}", "identifier={Id}"])]
    internal class WrongArgument : Base
    {
        public WrongArgument(CommandExecutionInfo info, ITextOutputProvider outputProvider)
            : base(info, outputProvider) { }
    }

    [Command(Name = "ra-runs-preset-alias")]
    [RowAction("Show", Command = "ra-target-named",
        Arguments = ["id={Id}", "name=from the action"])]
    internal class RunsPresetAlias : Base
    {
        public RunsPresetAlias(CommandExecutionInfo info, ITextOutputProvider outputProvider)
            : base(info, outputProvider) { }
    }

    [Command(Name = "ra-flag-and-equals")]
    [RowAction("Query", Command = "ra-target", Arguments = ["verbose", "wiql=State=Active"])]
    internal class FlagAndEquals : Base
    {
        public FlagAndEquals(CommandExecutionInfo info, ITextOutputProvider outputProvider)
            : base(info, outputProvider) { }
    }
}

/// <summary>
/// Tests that row actions travel in the --json schema, and that cmdui's mirror of the
/// schema reads them.
/// </summary>
[Collection(ProcessExitCodeCollection.Name)]
public class RowActionSchemaFixture
{
    private static async Task<string> GetSchemaJson()
    {
        var options = new DefaultProgramOptions
        {
            ApplicationName = "Test Sample Application",
            ConfigurationFolderName = "TestSampleApplication-Deleteable",
            OutputProvider = new StringBuilderTextOutputProvider(),
            UsesConfiguration = false
        };

        var program = new DefaultProgram(options, typeof(SampleCommand1).Assembly);

        var originalExitCode = Environment.ExitCode;

        try
        {
            await program.RunAsync(
                [ArgumentFrameworkConstants.ArgumentJson], TestContext.Current.CancellationToken);
        }
        finally
        {
            Environment.ExitCode = originalExitCode;
        }

        return ((StringBuilderTextOutputProvider)options.OutputProvider).GetResultOutput();
    }

    private static System.Text.Json.JsonElement GetCommand(
        System.Text.Json.JsonDocument document, string name)
    {
        return document.RootElement.GetProperty("Commands")
            .EnumerateArray()
            .Single(x => x.GetProperty("Name").GetString() == name);
    }

    [Fact]
    public async Task Schema_CarriesACommandsRowActions()
    {
        // act
        using var document = System.Text.Json.JsonDocument.Parse(await GetSchemaJson());

        var actions = GetCommand(document, ApplicationConstants.CommandName_Parts)
            .GetProperty("RowActions")
            .EnumerateArray()
            .ToList();

        // assert
        Assert.Equal(
            new[] { "Show", "History", "Retire", "Stock" },
            actions.Select(x => x.GetProperty("Name").GetString()));

        var show = actions[0];

        Assert.Equal(
            ApplicationConstants.CommandName_PartShow, show.GetProperty("CommandPath").GetString());
        Assert.Equal("{Id}", show.GetProperty("Arguments").GetProperty("id").GetString());
        Assert.Equal("Parts", show.GetProperty("Table").GetString());
        Assert.Equal(string.Empty, show.GetProperty("When").GetString());

        var retire = actions[2];

        Assert.Equal("State!=Retired", retire.GetProperty("When").GetString());
        Assert.Equal("State", retire.GetProperty("WhenColumn").GetString());
        Assert.Equal("Retired", retire.GetProperty("WhenValue").GetString());
        Assert.True(retire.GetProperty("WhenIsNegated").GetBoolean());
    }

    [Fact]
    public async Task Schema_ACommandWithNoRowActions_HasAnEmptyList()
    {
        using var document = System.Text.Json.JsonDocument.Parse(await GetSchemaJson());

        var actions = GetCommand(document, ApplicationConstants.CommandName_Table)
            .GetProperty("RowActions");

        Assert.Equal(System.Text.Json.JsonValueKind.Array, actions.ValueKind);
        Assert.Equal(0, actions.GetArrayLength());
    }

    [Fact]
    public async Task Schema_VersionIsUnchanged()
    {
        // Row actions were added without a new schema version, deliberately. A reader that
        // does not know the property ignores it, and a tool without it has no row actions,
        // which is what an empty list says too. A new version would make every cmdui
        // already installed refuse every tool built from here on, for nothing.
        using var document = System.Text.Json.JsonDocument.Parse(await GetSchemaJson());

        Assert.Equal(3, document.RootElement.GetProperty("SchemaVersion").GetInt32());
    }

    [Fact]
    public async Task CmdUi_ReadsRowActions()
    {
        // act
        var schema = Benday.CommandsFramework.CmdUi.Services.ToolSchemaService.ParseSchema(
            await GetSchemaJson());

        var parts = schema.Commands.Single(
            x => x.PathAsString == ApplicationConstants.CommandName_Parts);

        // assert
        Assert.Equal(4, parts.RowActions.Count);

        var retire = parts.RowActions[2];

        Assert.Equal("Retire", retire.Name);
        Assert.Equal("{Id}", retire.Arguments["id"]);
        Assert.True(retire.HasCondition);
        Assert.True(retire.WhenIsNegated);

        // the path is what finds the command to run
        Assert.Contains(schema.Commands, x => x.PathAsString == retire.CommandPath);

        Assert.False(parts.RowActions[0].HasCondition);
    }

    [Fact]
    public void CmdUi_ASchemaWithoutRowActions_ReadsAsNone()
    {
        // a tool built before row actions were in the schema
        var schema = Benday.CommandsFramework.CmdUi.Services.ToolSchemaService.ParseSchema(
            """{"SchemaVersion":3,"Commands":[{"Name":"old"}]}""");

        Assert.Empty(Assert.Single(schema.Commands).RowActions);
    }

    [Fact]
    public void AnActionThroughAnAlias_GetsTheRealPathAndTheAliasValues()
    {
        // arrange
        var registry = CommandRegistry.BuildFromTypes(
            [typeof(RowActionCommands.RunsPresetAlias), typeof(RowActionCommands.Target)]);

        var action = registry.Find("ra-runs-preset-alias")!.RowActions.Single();

        // act
        var info = CommandRowActionInfo.From(action, registry);

        // assert -- the action's own value wins over the alias's
        Assert.Equal("ra-target-named", info.CommandName);
        Assert.Equal("ra group target", info.CommandPath);
        Assert.Equal("{Id}", info.Arguments["id"]);
        Assert.Equal("from the action", info.Arguments["NAME"]);
    }

    [Fact]
    public void AnActionThatRunsNothing_HasNoPath()
    {
        var registry = CommandRegistry.BuildFromTypes(
            [typeof(RowActionCommands.RunsNothing), typeof(RowActionCommands.Target)]);

        var info = CommandRowActionInfo.From(
            registry.Find("ra-runs-nothing")!.RowActions.Single(), registry);

        Assert.Equal("no-such-command", info.CommandName);
        Assert.Equal(string.Empty, info.CommandPath);
    }
}
