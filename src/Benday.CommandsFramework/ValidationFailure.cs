namespace Benday.CommandsFramework;

/// <summary>
/// What kind of validation failure this is.
/// </summary>
public enum ValidationFailureKind
{
    /// <summary>
    /// A required argument has no value, or the value it has is not valid for its type or
    /// allowed values.
    /// </summary>
    InvalidArgument,

    /// <summary>
    /// A key was supplied on the command line that the command does not define. Only
    /// reported when StrictArgumentValidation is on.
    /// </summary>
    UnknownArgument,

    /// <summary>
    /// A rule about the combination of arguments was broken.
    /// </summary>
    RuleViolated,

    /// <summary>
    /// A required value that can come from stored configuration was neither supplied on the
    /// command line nor found in the configuration.
    /// </summary>
    MissingConfiguration,

    /// <summary>
    /// A value that can be found by searching was not supplied, and the search did not turn
    /// up exactly one match.
    /// </summary>
    DiscoveryFailed
}

/// <summary>
/// One reason a command's arguments are not valid.
/// </summary>
/// <remarks>
/// Validation used to return a list of IArgument, which meant every failure had to be
/// expressed as an argument -- and the proof that this was too narrow was UnknownArgument, a
/// fake IArgument invented to stand for a failure that is not about an argument the command
/// defines at all. A rule about the combination of arguments has no single argument to blame
/// either.
/// </remarks>
public sealed class ValidationFailure
{
    private ValidationFailure(
        ValidationFailureKind kind,
        string message,
        IReadOnlyList<string> argumentNames,
        IArgument? argument)
    {
        Kind = kind;
        Message = message;
        ArgumentNames = argumentNames;
        Argument = argument;
    }

    /// <summary>
    /// What kind of failure this is.
    /// </summary>
    public ValidationFailureKind Kind { get; }

    /// <summary>
    /// Human readable explanation.
    /// </summary>
    public string Message { get; }

    /// <summary>
    /// The arguments this failure is about. One name for an argument level failure, several
    /// for a rule.
    /// </summary>
    public IReadOnlyList<string> ArgumentNames { get; }

    /// <summary>
    /// The argument that failed, when the failure is about one the command defines.
    /// Null for an unknown argument or a broken rule.
    /// </summary>
    public IArgument? Argument { get; }

    public static ValidationFailure ForArgument(IArgument argument)
    {
        ArgumentNullException.ThrowIfNull(argument, nameof(argument));

        return new ValidationFailure(
            ValidationFailureKind.InvalidArgument,
            GetInvalidArgumentMessage(argument),
            [argument.Name],
            argument);
    }

    /// <summary>
    /// Says what the allowed values are when the argument has a list of them, because
    /// "not valid" on its own leaves the user guessing at what would be.
    /// </summary>
    private static string GetInvalidArgumentMessage(IArgument argument)
    {
        if (argument is IRejectedValueArgument { RejectedValue: { } rejectedValue })
        {
            return GetRejectedValueMessage(argument, rejectedValue);
        }

        var genericMessage = $"{argument.Name} is not valid or missing";

        if (argument.AllowedValues.Length == 0)
        {
            return genericMessage;
        }

        var allowedValues = $"Allowed values: {string.Join(", ", argument.AllowedValues)}";

        if (string.IsNullOrWhiteSpace(argument.Value) == true)
        {
            return $"{genericMessage}. {allowedValues}";
        }

        if (argument.AllowedValues.Contains(
            argument.Value, StringComparer.OrdinalIgnoreCase) == true)
        {
            // the value is on the list, so something else is wrong with it -- a file that
            // has to exist and does not, for example
            return genericMessage;
        }

        return $"{argument.Name}: '{argument.Value}' is not valid. {allowedValues}";
    }

    /// <summary>
    /// Says what was typed and what would have worked, for a value that could not be
    /// converted to the argument's type.
    /// </summary>
    private static string GetRejectedValueMessage(IArgument argument, string rejectedValue)
    {
        var expected = argument.DataType switch
        {
            ArgumentDataType.Int32 => "a whole number",
            ArgumentDataType.Boolean => "true or false",
            ArgumentDataType.DateTime => "a date",
            _ => $"a {argument.DataType} value"
        };

        return string.IsNullOrWhiteSpace(rejectedValue) == true
            ? $"{argument.Name} needs a value. Expected {expected}."
            : $"{argument.Name}: '{rejectedValue}' is not valid. Expected {expected}.";
    }

    /// <summary>
    /// A required argument that reads from stored configuration has no value from either
    /// place.
    /// </summary>
    /// <remarks>
    /// This exists so the message can say what to do about it. Without it, a missing
    /// configuration value shows up either as a generic "not valid or missing" or -- worse,
    /// and this is what actually happened in practice -- as an exception thrown from a lazy
    /// configuration getter part way through the command, after validation had already
    /// passed and the command had started doing work.
    /// </remarks>
    /// <param name="argument">The argument</param>
    /// <param name="setConfigurationCommandName">Name of the command that sets configuration
    /// values, so the message can name it</param>
    /// <param name="syntax">The argument syntax the program accepts, so the message tells the
    /// user to type something the parser will actually take</param>
    public static ValidationFailure ForMissingConfiguration(
        IArgument argument, string setConfigurationCommandName,
        ArgumentSyntax syntax = ArgumentSyntax.Both)
    {
        ArgumentNullException.ThrowIfNull(argument, nameof(argument));

        return new ValidationFailure(
            ValidationFailureKind.MissingConfiguration,
            $"{argument.Name} is required. Supply it with " +
            $"{syntax.FormatNameValue(argument.Name, "value")}, or store it " +
            $"once with: {setConfigurationCommandName} " +
            syntax.FormatNameValue(
                CommandFrameworkConstants.CommandArgName_ConfigName, argument.Name) + " " +
            syntax.FormatNameValue(
                CommandFrameworkConstants.CommandArgName_ConfigValue, "value"),
            [argument.Name],
            argument);
    }

    /// <summary>
    /// A value that can be found by searching was not supplied, and the search did not find
    /// exactly one match.
    /// </summary>
    /// <remarks>
    /// Finding nothing and finding several are different situations and get different
    /// messages -- "I could not find one" and "I found four, pick one" call for different
    /// things from the user, and telling them apart is most of what this feature is for.
    /// </remarks>
    /// <param name="argument">The argument</param>
    /// <param name="message">What the search found, or did not</param>
    public static ValidationFailure ForDiscovery(IArgument argument, string message)
    {
        ArgumentNullException.ThrowIfNull(argument, nameof(argument));

        return new ValidationFailure(
            ValidationFailureKind.DiscoveryFailed,
            message,
            [argument.Name],
            argument);
    }

    public static ValidationFailure ForUnknownArgument(string name)
    {
        return new ValidationFailure(
            ValidationFailureKind.UnknownArgument,
            $"Unknown argument: {name}",
            [name],
            null);
    }

    public static ValidationFailure ForRule(ArgumentRule rule, string message)
    {
        ArgumentNullException.ThrowIfNull(rule, nameof(rule));

        return new ValidationFailure(
            ValidationFailureKind.RuleViolated,
            message,
            rule.ArgumentNames,
            null);
    }

    public override string ToString() => Message;
}
