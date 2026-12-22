using Benday.CommandsFramework.Samples;

namespace Benday.CommandsFramework.Tests;

/// <summary>
/// Tests what the framework says was probably meant by a command name that is not one. A
/// suggestion that is usually wrong is worse than none, so as much of this is about what is
/// not suggested as about what is.
/// </summary>
public class CommandNameSuggestionFixture
{
    private static DefaultProgramOptions GetOptions(StringBuilderTextOutputProvider output)
    {
        return new DefaultProgramOptions
        {
            ApplicationName = "Test Sample Application",
            ConfigurationFolderName = "TestSampleApplication-Deleteable",
            OutputProvider = output,
            UsesConfiguration = false
        };
    }

    private static CommandRegistry GetRegistry()
    {
        return CommandRegistry.Build(
            GetOptions(new StringBuilderTextOutputProvider()), typeof(SampleCommand1).Assembly);
    }

    private static IReadOnlyList<string> Suggest(params string[] tokens)
    {
        return GetRegistry().GetSuggestions(tokens);
    }

    [Theory]
    [InlineData("greting", "greeting")]         // a letter missing
    [InlineData("greeeting", "greeting")]       // a letter added
    [InlineData("greetimg", "greeting")]        // a letter wrong
    [InlineData("progerss", "progress")]        // two letters swapped
    [InlineData("GREETNG", "greeting")]         // case does not count as a slip
    [InlineData("tabel", "table")]
    public void ASlipOfTheFingers_SuggestsTheName(string typed, string expected)
    {
        Assert.Equal(expected, Suggest(typed)[0]);
    }

    [Fact]
    public void ASlip_ComesBeforeANameThatMerelyContainsTheWord()
    {
        // 'greetin' is one letter from 'greeting' and is also inside 'async-greeting'
        var suggestions = Suggest("greetin");

        Assert.Equal("greeting", suggestions[0]);
        Assert.Contains("async-greeting", suggestions);
    }

    [Fact]
    public void PartOfAName_SuggestsTheNamesThatContainIt()
    {
        var suggestions = GetRegistry().GetSuggestions(["everybody"], maximum: 10);

        Assert.Equal(new[] { "greet-everybody", "async-greet-everybody" }, suggestions);
    }

    [Fact]
    public void TheRightWordsInTheWrongOrder_SuggestTheName()
    {
        Assert.Equal(
            new[] { "greet-everybody", "async-greet-everybody" },
            GetRegistry().GetSuggestions(["everybody-greet"], maximum: 10));
    }

    [Fact]
    public void AGroupOnItsOwn_SuggestsTheCommandsInIt()
    {
        // 'mytool widget' is not a command, and the commands in the group are exactly what
        // was being looked for
        Assert.Equal(new[] { "widget list", "widget show" }, Suggest("widget"));
    }

    [Fact]
    public void AGroupedCommand_IsSuggestedByItsFullName()
    {
        // a slip in the second word
        Assert.Equal("widget list", Suggest("widget", "lst")[0]);

        // the words the wrong way round
        Assert.Equal("widget list", Suggest("list", "widget")[0]);
    }

    [Fact]
    public void ValuesAfterTheName_DoNotGetInTheWay()
    {
        // nothing says where the name stops, so the positional value has to be ignored
        Assert.Equal("greeting", Suggest("greting", "Ann")[0]);
        Assert.Equal("greeting", Suggest("greting", "--name", "Ann")[0]);
        Assert.Equal("greeting", Suggest("greting", "/name:Ann")[0]);
    }

    [Fact]
    public void APlainAlias_SuggestsTheRealName()
    {
        // 'mycmd' is an alias of command-with-a-long-name, which is the name usage lists
        Assert.Equal(
            ApplicationConstants.CommandName_CommandWithCommandNameAliases, Suggest("mycmdd")[0]);

        Assert.Equal("widget show", Suggest("showwidgit")[0]);
    }

    [Fact]
    public void AnAliasThatSuppliesValues_SuggestsItself()
    {
        // deploy-prod runs deploy a particular way, and 'deploy' would not
        Assert.Equal(
            ApplicationConstants.CommandAlias_DeployProd,
            Suggest(ApplicationConstants.CommandAlias_DeployProd + "x")[0]);
    }

    [Theory]
    [InlineData("no-such-command")]
    [InlineData("xyzzy")]
    [InlineData("zz")]
    [InlineData("a")]           // in nearly every name, and far too little to go on
    [InlineData("e")]
    [InlineData("gtg")]         // letters of 'greeting' in order, which is not a word of it
    [InlineData("--verbose")]   // an option where the name should be
    [InlineData("")]
    public void NothingClose_SuggestsNothing(string typed)
    {
        Assert.Empty(Suggest(typed));
    }

    [Fact]
    public void AShortName_IsNotATypoOfEveryOtherShortName()
    {
        // 'mc' is an alias here. Two letters with one wrong is a different word.
        Assert.Empty(Suggest("mx"));
    }

    [Fact]
    public void NoTokens_SuggestsNothing()
    {
        Assert.Empty(GetRegistry().GetSuggestions([]));
        Assert.Empty(GetRegistry().GetSuggestions(null!));
    }

    [Fact]
    public void Suggestions_AreCappedAndNeverRepeat()
    {
        var registry = GetRegistry();

        // 'greet' is in a lot of names
        var few = registry.GetSuggestions(["gree"]);
        var many = registry.GetSuggestions(["gree"], maximum: 50);

        Assert.Equal(CommandRegistry.DefaultSuggestionCount, few.Count);
        Assert.True(many.Count > few.Count);
        Assert.Equal(many.Count, many.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(few, many.Take(few.Count));
    }

    [Fact]
    public void EverySuggestion_IsANameThatRuns()
    {
        var registry = GetRegistry();

        foreach (var typed in new[] { "gree", "widget", "comand", "deploy-pro", "config" })
        {
            foreach (var suggestion in registry.GetSuggestions([typed], maximum: 50))
            {
                Assert.NotNull(registry.Resolve(suggestion.Split(' ')));
            }
        }
    }

    [Fact]
    public void Message_OneSuggestion()
    {
        Assert.Equal(
            "Invalid command name 'tabel'. Did you mean 'table'?",
            GetRegistry().GetInvalidCommandNameMessage(["tabel"]));
    }

    [Fact]
    public void Message_SeveralSuggestions()
    {
        Assert.Equal(
            "Invalid command name 'widget'. Did you mean one of these? 'widget list', 'widget show'",
            GetRegistry().GetInvalidCommandNameMessage(["widget"]));
    }

    [Fact]
    public void Message_NothingClose_IsWhatItAlwaysWas()
    {
        Assert.Equal(
            "Invalid command name 'no-such-command'.",
            GetRegistry().GetInvalidCommandNameMessage(["no-such-command"]));
    }

    [Fact]
    public async Task RunningAMistypedCommand_SaysWhatWasMeant_OnTheErrorChannel()
    {
        // arrange
        var output = new StringBuilderTextOutputProvider();

        var program = new DefaultProgram(GetOptions(output), typeof(SampleCommand1).Assembly);

        // act
        var exitCode = await program.RunAsync(
            ["greting", "--name", "Ann"], TestContext.Current.CancellationToken);

        // assert -- it is still a failure, and nothing was run on a guess
        Assert.NotEqual(CommandFrameworkConstants.ExitCode_Success, exitCode);
        Assert.Contains(
            "Invalid command name 'greting'. Did you mean 'greeting'?", output.GetErrorOutput());
        Assert.DoesNotContain("Hello", output.GetOutput());
        Assert.Equal(string.Empty, output.GetResultOutput());
    }
}
