namespace Benday.CommandsFramework.Tests;

/// <summary>
/// Tests where an argument that uses both FromConfig() and WithDefaultValue() gets its value.
/// The default used to win over stored configuration, so the stored value was never read.
/// </summary>
public class ConfigurationPrecedenceFixture
{
    [Command(Name = "precedence-test", Description = "Reads a value with a default")]
    private class PrecedenceTestCommand : Command
    {
        public PrecedenceTestCommand(
            CommandExecutionInfo info, ITextOutputProvider outputProvider)
            : base(info, outputProvider)
        {
        }

        public override ArgumentCollection GetArguments()
        {
            var args = new ArgumentCollection();

            args.AddString("url").FromConfig().AsNotRequired().WithDefaultValue("default");

            return args;
        }

        public string Url { get; private set; } = string.Empty;

        protected override Task OnExecute(CancellationToken cancellationToken)
        {
            Url = Arguments.GetStringValue("url");

            return Task.CompletedTask;
        }
    }

    [Theory]
    [InlineData(null, null, "default")]
    [InlineData("stored", null, "stored")]
    [InlineData("stored", "typed", "typed")]
    [InlineData(null, "typed", "typed")]
    public async Task CommandLineBeatsConfigurationBeatsDefault(
        string? stored, string? typed, string expected)
    {
        // arrange
        var executionInfo = new ArgumentCollectionFactory().Parse(
            typed is null
                ? Utilities.GetStringArray("precedence-test")
                : Utilities.GetStringArray("precedence-test", $"--url={typed}"));

        executionInfo.Configuration =
            new InMemoryConfigurationManager("CommandsFrameworkTests-Deletable");

        if (stored is not null)
        {
            executionInfo.Configuration.SetValue("url", stored);
        }

        using var command = new PrecedenceTestCommand(
            executionInfo, new StringBuilderTextOutputProvider());

        // act
        var result = await command.ExecuteAsync(TestContext.Current.CancellationToken);

        // assert
        Assert.True(result.IsSuccess);
        Assert.Equal(expected, command.Url);
        Assert.Equal("default", command.Arguments["url"].DefaultValue);
    }
}
