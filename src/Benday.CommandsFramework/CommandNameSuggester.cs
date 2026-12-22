namespace Benday.CommandsFramework;

/// <summary>
/// Works out which command someone probably meant when what they typed is not one.
/// </summary>
/// <remarks>
/// Three ways of being nearly right are recognised, best first:
///
/// The name of a group on its own. 'mytool widget' is not a command, and the commands in
/// the group are exactly what was being looked for.
///
/// A slip of the fingers: a letter missing, added, wrong, or two swapped. Measured as the
/// number of such slips it takes to get from what was typed to a real name, and allowed in
/// proportion to the length -- one slip in a three letter name is a different word, and
/// three in a twenty letter name is a typo.
///
/// The right words, incompletely or in the wrong order. Every word typed has to appear in
/// the name, whole and unbroken, which finds 'getworkitem' from 'workitem' and 'widget list'
/// from 'list widget'. Letters merely scattered through a name in order do not count:
/// against a list of commands that matches nearly all of them, and a suggestion that is
/// usually wrong is worse than none.
/// </remarks>
internal static class CommandNameSuggester
{
    /// <summary>
    /// Shorter than this, a word is too little to go on: 'a' is in most names.
    /// </summary>
    private const int MinimumWordLength = 3;

    private static readonly char[] WordSeparators = [' ', '-', '_', '.'];

    /// <summary>
    /// The names worth suggesting, best first.
    /// </summary>
    /// <param name="registrations">Every command</param>
    /// <param name="tokens">The command line, starting where the command name should be</param>
    /// <param name="maximum">The most to suggest</param>
    public static IReadOnlyList<string> GetSuggestions(
        IReadOnlyList<CommandRegistration> registrations,
        IReadOnlyList<string> tokens,
        int maximum)
    {
        if (tokens is null || tokens.Count == 0 || maximum < 1)
        {
            return [];
        }

        var targets = GetTargets(registrations);

        // suggestion -> how good, lower being better
        var best = new Dictionary<string, int>(ArgumentCollection.ArgumentNameComparer);

        foreach (var typed in GetTypedNames(registrations, tokens))
        {
            foreach (var target in targets)
            {
                var rank = GetRank(typed, target);

                if (rank is null)
                {
                    continue;
                }

                if (best.TryGetValue(target.Suggestion, out var existing) == false ||
                    rank.Value < existing)
                {
                    best[target.Suggestion] = rank.Value;
                }
            }
        }

        return best
            .OrderBy(x => x.Value)
            .ThenBy(x => x.Key, StringComparer.OrdinalIgnoreCase)
            .Take(maximum)
            .Select(x => x.Key)
            .ToList();
    }

    /// <summary>
    /// What was typed as the command name, which is a guess: the name can be several words
    /// and nothing says where it stops and the values begin. So every length is tried, up
    /// to the longest name there is, stopping at anything that is plainly an option.
    /// </summary>
    private static List<string> GetTypedNames(
        IReadOnlyList<CommandRegistration> registrations, IReadOnlyList<string> tokens)
    {
        var longest = registrations.Count == 0 ? 1 : registrations.Max(x => x.Path.Count);

        var words = new List<string>();

        foreach (var token in tokens.Take(longest))
        {
            if (string.IsNullOrWhiteSpace(token) == true ||
                token.StartsWith("-", StringComparison.Ordinal) == true ||
                token.StartsWith("/", StringComparison.Ordinal) == true)
            {
                break;
            }

            words.Add(token.Trim());
        }

        var names = new List<string>();

        for (var length = words.Count; length >= 1; length--)
        {
            names.Add(string.Join(" ", words.Take(length)));
        }

        return names;
    }

    /// <summary>
    /// Everything a typed name is compared against, and what to suggest when it matches.
    /// </summary>
    /// <remarks>
    /// A plain alias suggests the command's real name, because that is the name the usage
    /// output lists. An alias that supplies argument values suggests itself: it runs the
    /// command a particular way, and the real name would not.
    /// </remarks>
    private static List<Target> GetTargets(IReadOnlyList<CommandRegistration> registrations)
    {
        var targets = new List<Target>();

        foreach (var registration in registrations)
        {
            var path = registration.PathAsString;

            targets.Add(new Target(path, path, registration.Group));

            // the last word of a grouped command on its own: 'lst' for 'widget list'
            if (registration.Path.Count > 1)
            {
                targets.Add(new Target(registration.Name, path, string.Empty));
            }

            foreach (var alias in registration.Aliases)
            {
                if (string.IsNullOrWhiteSpace(alias.Alias) == true)
                {
                    continue;
                }

                targets.Add(new Target(
                    alias.Alias,
                    alias.HasArguments == true ? alias.Alias : path,
                    string.Empty));
            }
        }

        return targets;
    }

    /// <summary>
    /// How good a match is, lower being better, or null for no match.
    /// </summary>
    private static int? GetRank(string typed, Target target)
    {
        const int GroupRank = 0;
        const int TypoRank = 10;
        const int WordsRank = 100;

        if (target.Group.Length > 0 &&
            ArgumentCollection.ArgumentNameComparer.Equals(typed, target.Group) == true)
        {
            return GroupRank;
        }

        var name = target.Name.ToLowerInvariant();
        var text = typed.ToLowerInvariant();

        var distance = GetDistance(text, name);

        if (distance <= GetAllowedSlips(Math.Min(text.Length, name.Length)))
        {
            return TypoRank + distance;
        }

        var words = text.Split(WordSeparators, StringSplitOptions.RemoveEmptyEntries);

        if (words.Length > 0 &&
            words.All(x => x.Length >= MinimumWordLength && name.Contains(x)) == true)
        {
            // the less of the name that is left over, the closer it was
            return WordsRank + Math.Max(name.Length - text.Length, 0);
        }

        return null;
    }

    /// <summary>
    /// How many slips a name of a given length is allowed and still be called a typo.
    /// </summary>
    private static int GetAllowedSlips(int length)
    {
        if (length <= 2)
        {
            return 0;
        }

        return length <= 5 ? 1 : length <= 10 ? 2 : 3;
    }

    /// <summary>
    /// How many slips it takes to get from one text to another, where a slip is a letter
    /// missing, added or wrong, or two next to each other swapped.
    /// </summary>
    internal static int GetDistance(string from, string to)
    {
        from ??= string.Empty;
        to ??= string.Empty;

        var previous2 = new int[to.Length + 1];
        var previous = new int[to.Length + 1];
        var current = new int[to.Length + 1];

        for (var j = 0; j <= to.Length; j++)
        {
            previous[j] = j;
        }

        for (var i = 1; i <= from.Length; i++)
        {
            current[0] = i;

            for (var j = 1; j <= to.Length; j++)
            {
                var cost = from[i - 1] == to[j - 1] ? 0 : 1;

                var value = Math.Min(
                    Math.Min(previous[j] + 1, current[j - 1] + 1),
                    previous[j - 1] + cost);

                if (i > 1 && j > 1 &&
                    from[i - 1] == to[j - 2] &&
                    from[i - 2] == to[j - 1])
                {
                    value = Math.Min(value, previous2[j - 2] + 1);
                }

                current[j] = value;
            }

            (previous2, previous, current) = (previous, current, previous2);
        }

        return previous[to.Length];
    }

    private sealed class Target
    {
        public Target(string name, string suggestion, string group)
        {
            Name = name;
            Suggestion = suggestion;
            Group = group ?? string.Empty;
        }

        public string Name { get; }

        public string Suggestion { get; }

        public string Group { get; }
    }
}
