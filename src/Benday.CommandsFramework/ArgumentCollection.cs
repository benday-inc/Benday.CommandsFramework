using System.Collections;
using System.Diagnostics;

namespace Benday.CommandsFramework;

// Argument names that are handled by the framework before a command's Validate() is called.
// These are skipped during unknown-argument detection so they don't produce false positives.

/// <summary>
/// Collection of arguments. Two common use cases: 1) create a
/// collection of arguments in order to describe what arguments are available
/// for a command and 2) to represent the arguments on a command with the values
/// populated from the command line.
/// </summary>
public class ArgumentCollection : IEnumerable<IArgument>
{
    // ReservedKeywords is the single source for these -- the same list is what usage output
    // shows, so the two can't drift apart
    private static readonly HashSet<string> _FrameworkReservedArgNames =
        new(ReservedKeywords.AllNames, StringComparer.OrdinalIgnoreCase);

    private readonly List<ArgumentRule> _Rules = new();

    /// <summary>
    /// Rules about the combination of argument values, as opposed to any one value. Added
    /// through the fluent methods -- ExactlyOneOf(), AtLeastOneOf(), MutuallyExclusive(),
    /// RequiredTogether() and When().
    /// </summary>
    public IReadOnlyList<ArgumentRule> Rules => _Rules;

    /// <summary>
    /// Adds a rule about the combination of argument values.
    /// </summary>
    /// <param name="rule">Rule to add</param>
    /// <returns>This collection, so calls can be chained</returns>
    public ArgumentCollection AddRule(ArgumentRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule, nameof(rule));

        _Rules.Add(rule);

        return this;
    }

    /// <summary>
    /// Replaces a rule that is being built up in stages.
    /// </summary>
    internal void ReplaceRule(ArgumentRule existing, ArgumentRule replacement)
    {
        var index = _Rules.IndexOf(existing);

        if (index < 0)
        {
            _Rules.Add(replacement);
        }
        else
        {
            _Rules[index] = replacement;
        }
    }

    /// <summary>
    /// Comparer used to match argument names and aliases supplied on the command line
    /// against the argument definitions for a command. Argument names are matched without
    /// regard to case, so '/Verbose', '/verbose' and '/VERBOSE' all reach the same argument.
    /// </summary>
    public static readonly StringComparer ArgumentNameComparer = StringComparer.OrdinalIgnoreCase;

    private readonly Dictionary<string, IArgument> _Arguments;

    /// <summary>
    /// Argument keys supplied on the command line that were not recognized by this command's
    /// argument definitions. Populated during SetValues(). Use this to detect typos or
    /// unsupported arguments.
    /// </summary>
    public List<string> UnrecognizedKeys { get; } = new();

    /// <summary>
    /// Constructor. Creates an empty argument collection.
    /// </summary>
    public ArgumentCollection()
    {
        _Arguments = new(ArgumentNameComparer);
    }

    /// <summary>
    /// Constructor. Creates the argument collection and populates it with 
    /// string arguments and values from the supplied dictionary.
    /// </summary>
    /// <param name="fromDictionary">Dictionary of keys and values that will be used to populate this argument collection</param>
    /// <exception cref="ArgumentNullException"></exception>
    /// <exception cref="InvalidOperationException"></exception>
    public ArgumentCollection(Dictionary<string, string> fromDictionary)
    {
        if (fromDictionary is null)
        {
            throw new ArgumentNullException(nameof(fromDictionary));
        }

        _Arguments = new(ArgumentNameComparer);

        foreach (var key in fromDictionary.Keys)
        {
            var value = fromDictionary[key];

            if (value is null)
            {
                throw new InvalidOperationException($"Value for key '{key}' is null.");
            }
            else
            {
                Add(key, value);
            }
        }
    }

    /// <summary>
    /// Constructor. Creates the argument collection and populates it with 
    /// arguments in the supplied dictionary.
    /// </summary>
    /// <param name="fromDictionary">Dictionary of keys and values that will be used to populate this argument collection</param>
    /// <exception cref="InvalidOperationException"></exception>
    public ArgumentCollection(Dictionary<string, IArgument> fromDictionary)
    {
        _Arguments = new(ArgumentNameComparer);

        foreach (var key in fromDictionary.Keys)
        {
            var value = fromDictionary[key];

            if (value is null)
            {
                throw new InvalidOperationException($"Value for key '{key}' is null.");
            }
            else
            {
                _Arguments.Add(key, value);
            }
        }
    }

    /// <summary>
    /// Add a string argument and value
    /// </summary>
    /// <param name="key">Name of the argument</param>
    /// <param name="value">Value for the argument</param>
    public void Add(string key, string value)
    {
        var arg = new StringArgument(key) { Value = value };

        _Arguments.Add(key, arg);
    }

    /// <summary>
    /// Add an argument to the collection
    /// </summary>
    /// <param name="key">Name of the argument</param>
    /// <param name="value">The populated argument to add</param>
    public void Add(string key, IArgument value)
    {
        if (_Arguments.ContainsKey(key) == true)
        {
            _Arguments.Remove(key);
        }

        _Arguments.Add(key, value);
    }

    /// <summary>
    /// Remove an argument
    /// </summary>
    /// <param name="key">Name of the argument to remove</param>
    public void Remove(string key)
    {
        _Arguments.Remove(key);
    }

    /// <summary>
    /// Collection of argument keys/names managed
    /// </summary>
    public Dictionary<string, IArgument>.KeyCollection Keys
    {
        get => _Arguments.Keys;
    }

    /// <summary>
    /// Does this collection have an argument with this name/key?
    /// </summary>
    /// <param name="key">Name of the argument</param>
    /// <returns>True if it exists in this collection</returns>
    public bool ContainsKey(string key)
    {
        return _Arguments.ContainsKey(key);
    }

    /// <summary>
    /// For an argument collection that already has arguments defined, 
    /// populate those argument definitions with values. This is typically
    /// the arguments from the command line.
    /// </summary>
    /// <param name="fromArguments">Key value pairs to set in to this collection</param>
    /// <exception cref="ArgumentNullException"></exception>
    public void SetValues(Dictionary<string, string> fromArguments)
    {
        if (fromArguments is null)
        {
            throw new ArgumentNullException(nameof(fromArguments));
        }

        if (fromArguments.Count == 0)
        {
            return;
        }
        else
        {
            var aliasedArgs = _Arguments.Values.
                Where(a => a.HasAlias == true).
                ToDictionary(a => a.Alias, a => a, ArgumentNameComparer);

            foreach (var key in fromArguments.Keys)
            {
                if (_Arguments.ContainsKey(key) == true)
                {
                    var targetArg = _Arguments[key];

                    SetValueOrReject(targetArg, fromArguments[key]);
                }
                else if (aliasedArgs.ContainsKey(key) == true)
                {
                    var targetArg = aliasedArgs[key];

                    SetValueOrReject(targetArg, fromArguments[key]);
                }
                else if (!_FrameworkReservedArgNames.Contains(key))
                {
                    UnrecognizedKeys.Add(key);
                }
            }
        }
    }

    /// <summary>
    /// Sets a value that a person supplied, so that one the argument cannot convert is
    /// reported by validation instead of being dropped.
    /// </summary>
    internal static void SetValueOrReject(IArgument argument, string value)
    {
        if (argument is IRejectedValueArgument rejecting)
        {
            rejecting.SetValueOrReject(value);
        }
        else
        {
            argument.TrySetValue(value);
        }
    }

    /// <summary>
    /// Enumerator
    /// </summary>
    /// <returns>Enumerator for the arguments in this collection</returns>
    public IEnumerator<IArgument> GetEnumerator()
    {
        return _Arguments.Values.GetEnumerator();
    }

    /// <summary>
    /// Enumerator
    /// </summary>
    /// <returns>Enumerator for the arguments in this collection</returns>
    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }

    /// <summary>
    /// Indexer. Get the argument by argument name
    /// </summary>
    /// <param name="key">Name of the argument</param>
    /// <returns>Returns the argument if it exists</returns>
    public IArgument this[string key]
    {
        get { return _Arguments[key]; }
    }

    /// <summary>
    /// Number of arguments in this collection
    /// </summary>
    public int Count
    {
        get { return _Arguments.Count; }
    }
}
