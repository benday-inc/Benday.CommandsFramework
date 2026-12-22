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

    [Command(Name = "ra-flag-and-equals")]
    [RowAction("Query", Command = "ra-target", Arguments = ["verbose", "wiql=State=Active"])]
    internal class FlagAndEquals : Base
    {
        public FlagAndEquals(CommandExecutionInfo info, ITextOutputProvider outputProvider)
            : base(info, outputProvider) { }
    }
}
