namespace Benday.CommandsFramework.CmdUi.Models;

public class ToolArgumentInfo
{
    public bool AllowEmptyValue { get; set; }
    public string DataType { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string FriendlyName { get; set; } = string.Empty;
    public bool HasValue { get; set; }
    public bool IsRequired { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Alias { get; set; } = string.Empty;
    public bool HasAlias { get; set; }
    public bool IsPositionalSource { get; set; }

    /// <summary>
    /// True when this argument reads its value from the tool's stored configuration.
    /// The value can still be overridden here.
    /// </summary>
    public bool IsFromConfig { get; set; }

    public string Value { get; set; } = string.Empty;

    /// <summary>
    /// The default value configured for this argument, if there is one.
    /// </summary>
    public string DefaultValue { get; set; } = string.Empty;

    /// <summary>
    /// True when an explicit default value was configured for this argument.
    /// </summary>
    public bool HasDefaultValue { get; set; }

    public string[] AllowedValues { get; set; } = [];

    /// <summary>
    /// Whether this argument's value is a path and, when it is, what kind of thing the
    /// path points at. "None", "File" or "Directory". Empty when the tool was built
    /// against a framework version that predates the property.
    /// </summary>
    public string PathType { get; set; } = string.Empty;

    /// <summary>
    /// For a file or directory argument, whether the path has to already exist.
    /// </summary>
    public bool MustExist { get; set; }

    /// <summary>
    /// What the tool searches for when this argument is left blank. Empty when it does not
    /// search.
    /// </summary>
    public string DiscoveryPattern { get; set; } = string.Empty;

    /// <summary>
    /// Directory the search looks in. Empty means the working directory.
    /// </summary>
    public string DiscoveryDirectory { get; set; } = string.Empty;

    /// <summary>
    /// Whether the search includes subdirectories.
    /// </summary>
    public bool DiscoveryIsRecursive { get; set; }

    /// <summary>
    /// True when the tool can find this argument's value by searching.
    /// </summary>
    public bool IsDiscoverable => string.IsNullOrWhiteSpace(DiscoveryPattern) == false;

    /// <summary>
    /// The value the tool uses when this argument is left out, or null when there is none.
    /// </summary>
    /// <remarks>
    /// A tool that predates HasDefaultValue still says HasValue for an argument with a
    /// default. Value on its own cannot be used: an integer with no default reports 0.
    /// </remarks>
    public string? EffectiveDefaultValue =>
        HasDefaultValue == true ? DefaultValue : HasValue == true ? Value : null;

    /// <summary>
    /// True when the form has to have a value before the command can run. An argument that
    /// the tool can fill in for itself -- from a default, saved configuration or a search --
    /// can be left blank even when it is required.
    /// </summary>
    public bool HasToBeEntered =>
        IsRequired == true &&
        AllowEmptyValue == false &&
        EffectiveDefaultValue is null &&
        IsFromConfig == false &&
        IsDiscoverable == false;

    /// <summary>
    /// True for a boolean that a checkbox cannot describe. A checkbox is either on or off,
    /// and these need a third state: not entered. cmdui cannot see what is in the tool's
    /// saved configuration, and a required boolean has to be answered either way.
    /// </summary>
    public bool NeedsBooleanChoice =>
        IsBoolean == true && (IsFromConfig == true || HasToBeEntered == true);

    /// <summary>
    /// Whether a checkbox for this argument is checked.
    /// </summary>
    /// <param name="value">What has been entered, empty when nothing has</param>
    public bool IsChecked(string value)
    {
        return string.Equals(
            string.IsNullOrEmpty(value) == true ? EffectiveDefaultValue : value,
            "true",
            StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// True when this argument is a boolean.
    /// </summary>
    public bool IsBoolean =>
        string.Equals(DataType, "Boolean", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// True when this argument holds a path to a file.
    /// </summary>
    public bool IsFile => string.Equals(PathType, "File", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// True when this argument holds a path to a directory.
    /// </summary>
    public bool IsDirectory => string.Equals(PathType, "Directory", StringComparison.OrdinalIgnoreCase);
}
