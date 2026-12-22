namespace Benday.CommandsFramework;

/// <summary>
/// Information about a command including name, description, and
/// required/optional arguments.
/// </summary>
public class CommandInfo
{
    public string Name { get; internal set; } = string.Empty;
    public string Description { get; internal set; } = string.Empty;
    public string Category { get; internal set; } = string.Empty;

    /// <summary>
    /// Group this command belongs to, which is part of how the command is typed. Empty for
    /// a flat command name. Unlike Category, which is only a display heading.
    /// </summary>
    public string Group { get; internal set; } = string.Empty;

    /// <summary>
    /// Alternate names that can be used on the command line in place of Name.
    /// These come from CommandAttribute.Aliases and are plain renames.
    /// </summary>
    public string[] Aliases { get; internal set; } = [];

    /// <summary>
    /// Aliases that supply argument values in addition to renaming the command.
    /// These come from CommandAliasAttribute.
    /// </summary>
    public List<CommandAliasInfo> CommandAliases { get; internal set; } = new();
    public ArgumentCollection Arguments { get; internal set; } = new ArgumentCollection();

    /// <summary>
    /// Rules about the combination of argument values. Declarative rather than a callback so
    /// that a form can apply them as it is being filled in rather than only on submit.
    /// </summary>
    public List<ArgumentRuleInfo> Rules { get; internal set; } = new();

    /// <summary>
    /// What a row of the table this command writes can be handed to, as declared with
    /// RowActionAttribute. Empty for a command that declares none, which is most of them.
    /// </summary>
    public List<CommandRowActionInfo> RowActions { get; internal set; } = new();
}
