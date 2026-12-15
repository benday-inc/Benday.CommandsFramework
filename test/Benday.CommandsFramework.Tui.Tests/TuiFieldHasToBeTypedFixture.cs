using Benday.CommandsFramework;
using Benday.CommandsFramework.Tui.Model;

namespace Benday.CommandsFramework.Tui.Tests;

/// <summary>
/// Tests which values end up on the command line. The rule is that a value is there exactly
/// when leaving it out would change the run, and what a run does without it depends on
/// stored configuration as well as on the argument's default.
/// </summary>
public class TuiFieldHasToBeTypedFixture
{
    /// <summary>
    /// Fields in the state a form leaves them in: values from configuration are already in
    /// the arguments, and nobody has typed anything.
    /// </summary>
    private static List<TuiField> OpenFields(
        ArgumentCollection args, Dictionary<string, string>? stored = null)
    {
        foreach (var item in stored ?? [])
        {
            args[item.Key].TrySetValue(item.Value);
        }

        var fields = args.Select(x => new TuiField(x)).ToList();

        foreach (var field in fields)
        {
            field.CaptureValueWhenLeftOut(isInvalid: field.IsValid() == false);
        }

        return fields;
    }

    private static string GetText(IEnumerable<TuiField> fields)
    {
        return TuiCommandLine.GetDisplayText("mytool", "run", fields, ArgumentSyntax.Posix);
    }

    [Fact]
    public void AStoredValueNobodyTouchedIsLeftOut()
    {
        // arrange -- it may well be a secret, and the run reads it from configuration anyway
        var args = new ArgumentCollection();
        args.AddString("api-key").FromConfig().AsRequired();

        // act
        var fields = OpenFields(args, new() { ["api-key"] = "secret" });

        // assert
        Assert.Equal("mytool run", GetText(fields));
    }

    [Fact]
    public void SettingAFieldBackToItsDefaultOverridesAStoredValue()
    {
        var args = new ArgumentCollection();
        args.AddString("url").FromConfig().AsNotRequired().WithDefaultValue("default");

        var fields = OpenFields(args, new() { ["url"] = "stored" });

        fields[0].TrySetValue("default");

        Assert.Equal("mytool run --url default", GetText(fields));
    }

    [Fact]
    public void SettingAFieldBackToItsStoredValueLeavesItOut()
    {
        var args = new ArgumentCollection();
        args.AddString("url").FromConfig().AsNotRequired().WithDefaultValue("default");

        var fields = OpenFields(args, new() { ["url"] = "stored" });

        fields[0].TrySetValue("other");
        fields[0].TrySetValue("stored");

        Assert.Equal("mytool run", GetText(fields));
    }

    [Fact]
    public void AFlagThatIsOnByDefaultCanBeTurnedOff()
    {
        // arrange
        var args = new ArgumentCollection();
        args.AddBoolean("color").AsNotRequired().AllowEmptyValue().WithDefaultValue(true);

        var fields = OpenFields(args);

        Assert.Equal("mytool run", GetText(fields));

        // act
        fields[0].TrySetValue(bool.FalseString);

        // assert -- attached with '=', because a flag does not take the next token as a value
        Assert.Equal("mytool run --color=False", GetText(fields));
    }

    [Fact]
    public void AFlagThatIsOnInConfigurationCanBeTurnedOff()
    {
        var args = new ArgumentCollection();
        args.AddBoolean("color").FromConfig().AsNotRequired().AllowEmptyValue();

        var fields = OpenFields(args, new() { ["color"] = "true" });

        fields[0].TrySetValue(bool.FalseString);

        Assert.Equal("mytool run --color=False", GetText(fields));
    }

    [Fact]
    public void ARequiredBooleanThatIsAnsweredNoIsWritten()
    {
        var args = new ArgumentCollection();
        args.AddBoolean("confirm").AsRequired();

        var fields = OpenFields(args);

        fields[0].TrySetValue(bool.FalseString);

        Assert.Equal("mytool run --confirm False", GetText(fields));
    }

    [Fact]
    public void APositionalValueAfterOneThatWasLeftAloneIsTypedByName()
    {
        // arrange -- written as a bare value it would be read as the first one
        var args = new ArgumentCollection();
        args.AddString("source").AsNotRequired()
            .WithDefaultValue("here").FromPositionalArgument(1);
        args.AddString("target").AsNotRequired().FromPositionalArgument(2);

        var fields = OpenFields(args);

        // act
        fields[1].TrySetValue("there");

        // assert
        Assert.Equal("mytool run --target there", GetText(fields));
        Assert.Equal(
            ["run", "--target=there"],
            TuiCommandLine.GetTokens("run", fields, ArgumentSyntax.Posix));
    }
}
