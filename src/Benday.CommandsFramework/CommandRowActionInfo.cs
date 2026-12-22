namespace Benday.CommandsFramework;

/// <summary>
/// A row action as it appears in the --json schema: what a RowActionAttribute on a command
/// said, with the command it runs already looked up.
/// </summary>
/// <remarks>
/// Flat, like ArgumentRuleInfo, so that something reading the schema needs no knowledge of
/// how the attribute is written. The condition is given both as it was typed and taken
/// apart, so a reader does not have to parse 'Column!=value' itself.
///
/// What the schema cannot say is which columns a table has. Those only exist once the
/// command has run, so a '{Key}' that names no column is something a reader finds out when
/// it has the rows.
/// </remarks>
public class CommandRowActionInfo
{
    /// <summary>
    /// What the action is called where it is offered.
    /// </summary>
    public string Name { get; internal set; } = string.Empty;

    /// <summary>
    /// The command the action runs, as the attribute wrote it. This can be an alias.
    /// </summary>
    public string CommandName { get; internal set; } = string.Empty;

    /// <summary>
    /// The real name of the command the action runs, group included, which is what to
    /// match against a command's Group and Name. Empty when there is no such command.
    /// </summary>
    public string CommandPath { get; internal set; } = string.Empty;

    /// <summary>
    /// The arguments to run it with, by name. A value can hold '{Key}' placeholders, each
    /// replaced with the text of the column with that key for the row. An empty value is a
    /// flag. When CommandName is an alias that supplies values, they are already in here,
    /// under anything the action itself sets.
    /// </summary>
    public Dictionary<string, string> Arguments { get; internal set; } = new();

    /// <summary>
    /// The name of the table the action belongs to. Empty for every table the command
    /// writes.
    /// </summary>
    public string Table { get; internal set; } = string.Empty;

    /// <summary>
    /// The condition as it was written, such as 'State!=Closed'. Empty for every row.
    /// </summary>
    public string When { get; internal set; } = string.Empty;

    /// <summary>
    /// The key of the column the condition looks at. Empty when there is no condition.
    /// </summary>
    public string WhenColumn { get; internal set; } = string.Empty;

    /// <summary>
    /// The text the condition compares the column with, case ignored.
    /// </summary>
    public string WhenValue { get; internal set; } = string.Empty;

    /// <summary>
    /// True when the action is offered on rows where the column is anything but WhenValue.
    /// </summary>
    public bool WhenIsNegated { get; internal set; }

    /// <summary>
    /// Describes a row action for the schema.
    /// </summary>
    /// <param name="action">The action, as the registry holds it</param>
    /// <param name="registry">The tool's commands, for looking up the one it runs</param>
    public static CommandRowActionInfo From(RowActionInfo action, CommandRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(registry);

        var arguments = new Dictionary<string, string>(ArgumentCollection.ArgumentNameComparer);

        // an action that runs a [CommandAlias] gets the values the alias supplies. Folding
        // them in here saves every reader of the schema from looking the alias up.
        var alias = registry.FindAlias(action.CommandName);

        if (alias is not null)
        {
            foreach (var argument in alias.Arguments)
            {
                arguments[argument.Key] = argument.Value;
            }
        }

        foreach (var argument in action.Arguments)
        {
            arguments[argument.Key] = argument.Value;
        }

        return new CommandRowActionInfo
        {
            Name = action.Name,
            CommandName = action.CommandName,
            CommandPath = registry.Find(action.CommandName)?.PathAsString ?? string.Empty,
            Arguments = arguments,
            Table = action.Table,
            When = action.When,
            WhenColumn = action.IsConditionValid == true ? action.ConditionColumn : string.Empty,
            WhenValue = action.IsConditionValid == true ? action.ConditionValue : string.Empty,
            WhenIsNegated = action.IsConditionValid == true && action.IsConditionNegated
        };
    }
}
