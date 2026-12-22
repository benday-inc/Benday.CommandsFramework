using Benday.CommandsFramework.DataFormatting;

namespace Benday.CommandsFramework.Tui.Model;

/// <summary>
/// Something that can be done with one particular row: a command to run, and the arguments
/// the row fills in.
/// </summary>
public sealed class TuiRowAction
{
    internal TuiRowAction(
        RowActionInfo info,
        TuiCommandItem? command,
        IReadOnlyDictionary<string, string> presetArguments,
        string unavailableReason)
    {
        Info = info;
        Command = command;
        PresetArguments = presetArguments;
        UnavailableReason = unavailableReason ?? string.Empty;
    }

    /// <summary>
    /// What the command that wrote the table declared.
    /// </summary>
    public RowActionInfo Info { get; }

    /// <summary>
    /// What the action is called.
    /// </summary>
    public string Name => Info.Name;

    /// <summary>
    /// The command it runs, or null when there is no such command.
    /// </summary>
    public TuiCommandItem? Command { get; }

    /// <summary>
    /// The values to open the command's form with: what the row fills in, on top of what
    /// was typed for the command that wrote the table.
    /// </summary>
    public IReadOnlyDictionary<string, string> PresetArguments { get; }

    /// <summary>
    /// Can it be run on this row?
    /// </summary>
    public bool IsAvailable => UnavailableReason.Length == 0 && Command is not null;

    /// <summary>
    /// Why it cannot be run on this row. Empty when it can.
    /// </summary>
    public string UnavailableReason { get; }

    /// <inheritdoc />
    public override string ToString() => Name;
}

/// <summary>
/// Works out what can be done with a row of a table a command wrote.
/// </summary>
/// <remarks>
/// The actions come from the RowAction attributes on the command that wrote the table.
/// What this adds is the row: which actions apply to it, and what its values make of their
/// arguments.
///
/// Arguments carry over. Whatever was typed for the command that wrote the table is offered
/// to the command the action runs, and that command takes the ones it has an argument for.
/// A tool's commands tend to share a handful of arguments -- which server, which project --
/// and without this every action would have to repeat them, and one always would not.
/// Values that came from stored configuration are not carried, because the next command
/// reads them from the same place.
/// </remarks>
public sealed class TuiRowActionSource
{
    private readonly CommandRegistry _Registry;
    private readonly CommandRegistration _Source;
    private readonly Dictionary<string, string> _Carried;

    /// <summary>
    /// Constructor.
    /// </summary>
    /// <param name="registry">The tool's commands</param>
    /// <param name="source">The command that wrote the table</param>
    /// <param name="carriedArguments">What was typed for that command, by argument name</param>
    public TuiRowActionSource(
        CommandRegistry registry,
        CommandRegistration source,
        IReadOnlyDictionary<string, string>? carriedArguments = null)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(source);

        _Registry = registry;
        _Source = source;
        _Carried = new Dictionary<string, string>(ArgumentCollection.ArgumentNameComparer);

        foreach (var argument in carriedArguments ?? new Dictionary<string, string>())
        {
            _Carried[argument.Key] = argument.Value;
        }
    }

    /// <summary>
    /// The actions of the command a form is for, carrying what the form was filled in with.
    /// </summary>
    /// <param name="session">The session</param>
    /// <param name="form">The form the table's command was run from</param>
    public static TuiRowActionSource FromForm(TuiSession session, TuiCommandForm form)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(form);

        // exactly the fields that are on the command line: a value nobody typed came from
        // a default or from stored configuration, and the next command has its own of both
        var carried = form.Fields
            .Where(x => x.HasToBeTyped == true)
            .ToDictionary(
                x => x.Name, x => x.Value, ArgumentCollection.ArgumentNameComparer);

        return new TuiRowActionSource(session.Registry, form.Command.Registration, carried);
    }

    /// <summary>
    /// Does the command declare anything for a table with this name?
    /// </summary>
    /// <param name="table">The table</param>
    public bool HasActionsFor(CommandTable table)
    {
        ArgumentNullException.ThrowIfNull(table);

        return _Source.RowActions.Any(x => x.AppliesToTable(table.Name));
    }

    /// <summary>
    /// What can be done with a row, in the order the command declared it.
    /// </summary>
    /// <remarks>
    /// An action whose condition the row does not meet is left out: 'Close' on a row that
    /// is already closed is not something to offer and then refuse. An action that is
    /// broken -- it names a column the table does not have, or a command that does not
    /// exist -- is kept and says why, because that is a mistake in the tool and hiding it
    /// would hide the mistake.
    /// </remarks>
    /// <param name="table">The table</param>
    /// <param name="row">The row</param>
    public IReadOnlyList<TuiRowAction> GetActions(CommandTable table, CommandTableRow row)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(row);

        var actions = new List<TuiRowAction>();

        foreach (var info in _Source.RowActions)
        {
            if (info.AppliesToTable(table.Name) == false || info.Name.Length == 0)
            {
                continue;
            }

            var missing = new List<string>();

            if (IsOfferedOn(info, table, row, missing) == false)
            {
                continue;
            }

            actions.Add(Resolve(info, table, row, missing));
        }

        return actions;
    }

    private static bool IsOfferedOn(
        RowActionInfo info, CommandTable table, CommandTableRow row, List<string> missing)
    {
        if (info.HasCondition == false || info.IsConditionValid == false)
        {
            return true;
        }

        if (table.TryGetColumn(info.ConditionColumn, out var column) == false)
        {
            // cannot tell, so it is shown and says what is wrong
            missing.Add(info.ConditionColumn);

            return true;
        }

        var matches = string.Equals(
            row.GetText(column).Trim(),
            info.ConditionValue,
            StringComparison.CurrentCultureIgnoreCase);

        return matches != info.IsConditionNegated;
    }

    private TuiRowAction Resolve(
        RowActionInfo info, CommandTable table, CommandTableRow row, List<string> missing)
    {
        var presets = new Dictionary<string, string>(
            _Carried, ArgumentCollection.ArgumentNameComparer);

        // an action can run an alias that supplies values of its own, which come before
        // what the action says and after what was carried
        var alias = _Registry.FindAlias(info.CommandName);

        if (alias is not null)
        {
            foreach (var argument in alias.Arguments)
            {
                presets[argument.Key] = argument.Value;
            }
        }

        foreach (var argument in info.Arguments)
        {
            presets[argument.Key] = RowActionInfo.ReplacePlaceholders(
                argument.Value,
                key =>
                {
                    if (table.TryGetColumn(key, out var column) == true)
                    {
                        return row.GetText(column);
                    }

                    missing.Add(key);

                    return string.Empty;
                });
        }

        var target = _Registry.Find(info.CommandName);

        var reason = string.Empty;

        if (target is null)
        {
            reason = $"'{info.CommandName}' is not a command.";
        }
        else if (missing.Count > 0)
        {
            var names = string.Join(
                ", ",
                missing
                    .Distinct(ArgumentCollection.ArgumentNameComparer)
                    .Select(x => $"'{x}'"));

            reason = missing.Distinct(ArgumentCollection.ArgumentNameComparer).Count() == 1
                ? $"The table has no column {names}."
                : $"The table has no columns {names}.";
        }

        return new TuiRowAction(
            info, target is null ? null : new TuiCommandItem(target), presets, reason);
    }
}
