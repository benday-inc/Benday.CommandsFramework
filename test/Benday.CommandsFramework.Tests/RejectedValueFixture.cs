using Benday.CommandsFramework.Samples;

namespace Benday.CommandsFramework.Tests;

/// <summary>
/// Tests that a supplied value an argument cannot convert is reported. It used to be dropped,
/// so a typo in an optional argument ran the command with a value nobody asked for.
/// </summary>
public class RejectedValueFixture
{
    [Command(Name = "rejected-value-test", Description = "Takes one of each type")]
    private class RejectedValueTestCommand : Command
    {
        public RejectedValueTestCommand(
            CommandExecutionInfo info, ITextOutputProvider outputProvider)
            : base(info, outputProvider)
        {
        }

        public override ArgumentCollection GetArguments()
        {
            var args = new ArgumentCollection();

            args.AddInt32("count").AsNotRequired();
            args.AddInt32("retries").AsRequired().WithDefaultValue(3);
            args.AddInt32("stored").FromConfig().AsNotRequired();
            args.AddBoolean("enabled").AsNotRequired();
            args.AddDateTime("start").WithAlias("s").AsNotRequired();

            return args;
        }

        protected override Task OnExecute(CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }
    }

    private static RejectedValueTestCommand GetCommand(
        InMemoryConfigurationManager? configuration, params string[] args)
    {
        var executionInfo = new ArgumentCollectionFactory().Parse(
            Utilities.GetStringArray(new[] { "rejected-value-test" }.Concat(args).ToArray()));

        executionInfo.Configuration =
            configuration ?? new InMemoryConfigurationManager("CommandsFrameworkTests-Deletable");

        return new RejectedValueTestCommand(executionInfo, new StringBuilderTextOutputProvider());
    }

    [Theory]
    [InlineData("--count=abc", "count: 'abc' is not valid. Expected a whole number.")]
    [InlineData("--retries=abc", "retries: 'abc' is not valid. Expected a whole number.")]
    [InlineData("--enabled=maybe", "enabled: 'maybe' is not valid. Expected true or false.")]
    [InlineData("--start=whenever", "start: 'whenever' is not valid. Expected a date.")]
    [InlineData("-s=whenever", "start: 'whenever' is not valid. Expected a date.")]
    [InlineData("--count=", "count needs a value. Expected a whole number.")]
    [InlineData("--enabled", "enabled needs a value. Expected true or false.")]
    public async Task UnusableValue_FailsValidation(string argument, string expected)
    {
        // arrange
        using var command = GetCommand(null, argument);

        // act
        var result = await command.ExecuteAsync(TestContext.Current.CancellationToken);

        // assert
        Assert.Equal(CommandExecutionStatus.ValidationFailed, result.Status);
        Assert.Equal(expected, Assert.Single(result.ValidationFailures).Message);
    }

    [Fact]
    public async Task NothingSupplied_IsStillValid()
    {
        using var command = GetCommand(null);

        var result = await command.ExecuteAsync(TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public void UsableValueSetAfterwards_ClearsTheFailure()
    {
        // arrange -- a form validates first and lets the user fix what is wrong
        using var command = GetCommand(null, "--count=abc");

        Assert.Single(command.ValidateArguments());

        // act
        command.Arguments["count"].TrySetValue("7");

        // assert
        Assert.Empty(command.ValidateArguments());
    }

    [Fact]
    public void UnusableConfigurationValue_SaysWhatIsWrongWithIt()
    {
        // arrange
        var configuration = new InMemoryConfigurationManager("CommandsFrameworkTests-Deletable");
        configuration.SetValue("stored", "abc");

        using var command = GetCommand(configuration);

        // act
        var failure = Assert.Single(command.ValidateArguments());

        // assert
        Assert.Equal(ValidationFailureKind.InvalidArgument, failure.Kind);
        Assert.Equal("stored: 'abc' is not valid. Expected a whole number.", failure.Message);
    }

    [Fact]
    public void CommandLine_OverridesAnUnusableConfigurationValue()
    {
        // arrange
        var configuration = new InMemoryConfigurationManager("CommandsFrameworkTests-Deletable");
        configuration.SetValue("stored", "abc");

        using var command = GetCommand(configuration, "--stored=5");

        // act & assert
        Assert.Empty(command.ValidateArguments());
        Assert.Equal(5, command.Arguments.GetInt32Value("stored"));
    }

    [Fact]
    public void MustExist_OptionalPathWithNoValue_IsValid()
    {
        var args = new ArgumentCollection();

        args.AddFile("file").AsNotRequired().MustExist();
        args.AddDirectory("directory").AsNotRequired().MustExist();

        Assert.All(args, x => Assert.True(x.Validate()));
    }

    [Fact]
    public void MustExist_OptionalPathThatIsNotThere_IsNotValid()
    {
        var args = new ArgumentCollection();

        args.AddFile("file").AsNotRequired().MustExist();
        args.AddDirectory("directory").AsNotRequired().MustExist();

        Assert.All(args, x =>
        {
            x.TrySetValue(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));
            Assert.False(x.Validate());
        });
    }

    [Fact]
    public void MustExist_RequiredPathWithNoValue_IsNotValid()
    {
        var args = new ArgumentCollection();

        args.AddFile("file").AsRequired().MustExist();
        args.AddDirectory("directory").AsRequired().MustExist();

        Assert.All(args, x => Assert.False(x.Validate()));
    }
}
