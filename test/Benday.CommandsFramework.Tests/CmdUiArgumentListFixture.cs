using Benday.CommandsFramework.CmdUi.Models;
using Benday.CommandsFramework.CmdUi.Services;

namespace Benday.CommandsFramework.Tests;

/// <summary>
/// Tests what cmdui sends to a tool for what was entered in a form. It only sends what was
/// entered, because the command line beats the tool's saved configuration and cmdui cannot
/// see what is saved.
/// </summary>
public class CmdUiArgumentListFixture
{
    private static List<string> Build(
        ToolArgumentInfo[] arguments, Dictionary<string, string> values,
        bool posix = true, string group = "")
    {
        var command = new ToolCommandInfo
        {
            Name = "run",
            Group = group,
            Arguments = [.. arguments]
        };

        return CommandExecutionService.BuildArgumentList(command, values, posix);
    }

    private static ToolArgumentInfo Flag(string defaultValue = "") => new()
    {
        Name = "color",
        DataType = "Boolean",
        AllowEmptyValue = true,
        HasDefaultValue = defaultValue.Length > 0,
        DefaultValue = defaultValue
    };

    [Fact]
    public void BlankFieldsAreNotSent()
    {
        ToolArgumentInfo[] arguments =
        [
            new() { Name = "url", DataType = "String", IsFromConfig = true,
                HasDefaultValue = true, DefaultValue = "default", Value = "default" },
            new() { Name = "count", DataType = "Int32", Value = "0" }
        ];

        Assert.Equal(["run"], Build(arguments, new() { ["url"] = "", ["count"] = "" }));
    }

    [Fact]
    public void AnEnteredValueIsSentEvenWhenItIsTheDefault()
    {
        // something else may be saved, and this is the only way to override it
        ToolArgumentInfo[] arguments =
        [
            new() { Name = "url", DataType = "String", HasDefaultValue = true,
                DefaultValue = "default" }
        ];

        Assert.Equal(["run", "--url=default"], Build(arguments, new() { ["url"] = "default" }));
        Assert.Equal(
            ["run", "/url:default"], Build(arguments, new() { ["url"] = "default" }, posix: false));
    }

    [Theory]
    [InlineData("", "run")]
    [InlineData("true", "run --color")]
    [InlineData("false", "run --color=false")]
    public void Flags(string entered, string expected)
    {
        var actual = Build([Flag()], new() { ["color"] = entered });

        Assert.Equal(expected, string.Join(' ', actual));
    }

    [Fact]
    public void AFlagThatIsOnByDefaultShowsAsChecked()
    {
        Assert.True(Flag("True").IsChecked(""));
        Assert.False(Flag("True").IsChecked("false"));
        Assert.False(Flag().IsChecked(""));
        Assert.True(Flag().IsChecked("true"));
    }

    [Fact]
    public void APositionalValueAfterABlankOneIsSentByName()
    {
        ToolArgumentInfo[] arguments =
        [
            new() { Name = "target", IsPositionalSource = true, Alias = "POSITION_2" },
            new() { Name = "source", IsPositionalSource = true, Alias = "POSITION_1" }
        ];

        Assert.Equal(["run", "--target=b"], Build(arguments, new() { ["target"] = "b" }));
        Assert.Equal(
            ["run", "a", "b"],
            Build(arguments, new() { ["source"] = "a", ["target"] = "b" }));
    }

    [Fact]
    public void ACommandInAGroupIsSentAsSeparateWords()
    {
        Assert.Equal(["widget", "run"], Build([], [], group: "widget"));
    }

    [Fact]
    public void OnlyArgumentsTheToolCannotFillInHaveToBeEntered()
    {
        Assert.True(new ToolArgumentInfo { IsRequired = true }.HasToBeEntered);

        Assert.False(new ToolArgumentInfo { IsRequired = false }.HasToBeEntered);
        Assert.False(
            new ToolArgumentInfo { IsRequired = true, IsFromConfig = true }.HasToBeEntered);
        Assert.False(
            new ToolArgumentInfo { IsRequired = true, DiscoveryPattern = "*.sln" }.HasToBeEntered);
        Assert.False(
            new ToolArgumentInfo
            {
                IsRequired = true, HasDefaultValue = true, DefaultValue = "x"
            }.HasToBeEntered);

        // a tool from before HasDefaultValue says HasValue for an argument with a default
        var old = new ToolArgumentInfo { IsRequired = true, HasValue = true, Value = "x" };

        Assert.False(old.HasToBeEntered);
        Assert.Equal("x", old.EffectiveDefaultValue);
    }

    [Fact]
    public void AliasHintsUseTheToolsSyntax()
    {
        var alias = new ToolCommandAliasInfo
        {
            Arguments = new() { ["environment"] = "production", ["verbose"] = "" }
        };

        Assert.Equal(
            "--environment=production --verbose",
            CommandExecutionService.FormatAliasArguments(alias, posix: true));
        Assert.Equal(
            "/environment:production /verbose",
            CommandExecutionService.FormatAliasArguments(alias, posix: false));
    }
}
