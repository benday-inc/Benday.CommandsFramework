namespace Benday.CommandsFramework;

/// <summary>
/// An argument that remembers a supplied value it could not convert.
/// </summary>
/// <remarks>
/// TrySetValue() returns false for a value it cannot convert and leaves the argument alone.
/// Nothing looked at that result, so '--count abc' on an optional argument ran the command as
/// though '--count' had never been typed. Keeping the rejected text is what lets validation
/// report it.
///
/// This is internal, and not part of IArgument, because every member of IArgument ends up in
/// the --json schema.
/// </remarks>
internal interface IRejectedValueArgument
{
    /// <summary>
    /// The text that could not be converted. Null when there is nothing to report.
    /// </summary>
    string? RejectedValue { get; }

    /// <summary>
    /// Sets the value, remembering the text when it cannot be converted.
    /// </summary>
    /// <param name="input">Value as string</param>
    void SetValueOrReject(string input);
}
