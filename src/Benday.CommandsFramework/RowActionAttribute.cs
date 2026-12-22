namespace Benday.CommandsFramework;

/// <summary>
/// Says that a row of the table this command writes can be handed to another command.
/// </summary>
/// <remarks>
/// A command that lists things and a command that does something to one of them are usually
/// both there already. This is the join between them: something showing the list can offer
/// the second command on a row and fill in its arguments from the row.
/// <code>
/// [Command(Name = "listworkitems")]
/// [RowAction("Show", Command = "getworkitem", Arguments = new[] { "id={Id}" })]
/// [RowAction("Close", Command = "setworkitemstate",
///     Arguments = new[] { "id={Id}", "state=Closed" }, When = "State!=Closed")]
/// </code>
/// Arguments are written the way they are on a CommandAlias: 'name=value', or a bare name
/// for a flag. '{Key}' in a value is replaced with the text of the column that has that key,
/// for the row the action is run on.
///
/// Nothing in the framework's console output uses this. It is read by an interface that
/// shows a table as rows, such as the terminal interface.
/// </remarks>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class RowActionAttribute : Attribute
{
    /// <summary>
    /// Constructor.
    /// </summary>
    /// <param name="name">What the action is called where it is offered, such as "Show"</param>
    public RowActionAttribute(string name)
    {
        Name = name ?? string.Empty;
    }

    /// <summary>
    /// What the action is called where it is offered.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// The command the action runs, by its name as typed: 'getworkitem', or 'widget show'
    /// for a command in a group. An alias works too.
    /// </summary>
    public string Command { get; set; } = string.Empty;

    /// <summary>
    /// The arguments to run it with: 'name=value', or a bare name for a flag. '{Key}' in a
    /// value is replaced with the text of that column for the row.
    /// </summary>
    public string[] Arguments { get; set; } = [];

    /// <summary>
    /// The name of the table the action belongs to, for a command that writes more than one.
    /// Blank for every table the command writes.
    /// </summary>
    public string Table { get; set; } = string.Empty;

    /// <summary>
    /// Which rows the action is offered on: 'Key=value' for rows where that column has that
    /// text, or 'Key!=value' for rows where it does not. Blank for every row.
    /// </summary>
    public string When { get; set; } = string.Empty;
}
