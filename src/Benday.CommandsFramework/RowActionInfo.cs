using System.Text.RegularExpressions;

namespace Benday.CommandsFramework;

/// <summary>
/// A row action, as the registry holds it: what a RowActionAttribute said, taken apart.
/// </summary>
public sealed class RowActionInfo
{
    private static readonly Regex Placeholder = new(@"\{([^{}]+)\}", RegexOptions.Compiled);

    internal RowActionInfo(RowActionAttribute attribute)
    {
        Name = (attribute.Name ?? string.Empty).Trim();
        CommandName = (attribute.Command ?? string.Empty).Trim();
        Table = (attribute.Table ?? string.Empty).Trim();
        When = (attribute.When ?? string.Empty).Trim();

        var arguments = new Dictionary<string, string>(ArgumentCollection.ArgumentNameComparer);

        foreach (var argument in attribute.Arguments ?? [])
        {
            if (string.IsNullOrWhiteSpace(argument) == true)
            {
                continue;
            }

            var separator = argument.IndexOf('=');

            // no value is how a flag is supplied, the same as on a CommandAlias
            if (separator < 0)
            {
                arguments[argument.Trim()] = string.Empty;
            }
            else
            {
                arguments[argument.Substring(0, separator).Trim()] =
                    argument.Substring(separator + 1);
            }
        }

        Arguments = arguments;

        ParseCondition();
    }

    /// <summary>
    /// What the action is called where it is offered.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// The command the action runs, as typed.
    /// </summary>
    public string CommandName { get; }

    /// <summary>
    /// The arguments to run it with, by name. A value can hold '{Key}' placeholders; an
    /// empty value is a flag.
    /// </summary>
    public IReadOnlyDictionary<string, string> Arguments { get; }

    /// <summary>
    /// The table the action belongs to, or blank for every table the command writes.
    /// </summary>
    public string Table { get; }

    /// <summary>
    /// The condition as it was written, or blank for every row.
    /// </summary>
    public string When { get; }

    /// <summary>
    /// Is the action only offered on some rows?
    /// </summary>
    public bool HasCondition => When.Length > 0;

    /// <summary>
    /// Could the condition be read? False for one with no '=' in it or no column before it.
    /// </summary>
    public bool IsConditionValid { get; private set; } = true;

    /// <summary>
    /// The key of the column the condition looks at. Blank when there is no condition.
    /// </summary>
    public string ConditionColumn { get; private set; } = string.Empty;

    /// <summary>
    /// The text the condition compares the column with.
    /// </summary>
    public string ConditionValue { get; private set; } = string.Empty;

    /// <summary>
    /// True for 'Key!=value': the action is offered where the column is anything else.
    /// </summary>
    public bool IsConditionNegated { get; private set; }

    /// <summary>
    /// Does the action belong to a table with this name?
    /// </summary>
    /// <param name="tableName">The table's name</param>
    public bool AppliesToTable(string? tableName)
    {
        return Table.Length == 0 ||
            ArgumentCollection.ArgumentNameComparer.Equals(Table, (tableName ?? string.Empty).Trim());
    }

    /// <summary>
    /// The column keys named by '{Key}' placeholders in a piece of text.
    /// </summary>
    /// <param name="text">The text</param>
    public static IReadOnlyList<string> GetPlaceholders(string? text)
    {
        return Placeholder
            .Matches(text ?? string.Empty)
            .Cast<Match>()
            .Select(x => x.Groups[1].Value.Trim())
            .ToList();
    }

    /// <summary>
    /// Fills in the '{Key}' placeholders in a piece of text.
    /// </summary>
    /// <param name="text">The text</param>
    /// <param name="getValue">Gets the text for a key</param>
    public static string ReplacePlaceholders(string? text, Func<string, string> getValue)
    {
        ArgumentNullException.ThrowIfNull(getValue);

        return Placeholder.Replace(
            text ?? string.Empty, match => getValue(match.Groups[1].Value.Trim()) ?? string.Empty);
    }

    private void ParseCondition()
    {
        if (HasCondition == false)
        {
            return;
        }

        var separator = When.IndexOf('=');

        if (separator < 1)
        {
            IsConditionValid = false;

            return;
        }

        IsConditionNegated = When[separator - 1] == '!';

        ConditionColumn = When
            .Substring(0, IsConditionNegated == true ? separator - 1 : separator)
            .Trim();

        ConditionValue = When.Substring(separator + 1).Trim();

        IsConditionValid = ConditionColumn.Length > 0;
    }

    /// <inheritdoc />
    public override string ToString() => $"{Name} -> {CommandName}";
}
