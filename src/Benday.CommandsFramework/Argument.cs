using System.ComponentModel.DataAnnotations;
using System.Xml.Linq;

namespace Benday.CommandsFramework;


/// <summary>
/// Base class for arguments
/// </summary>
/// <typeparam name="T">The data type for the argument</typeparam>
public abstract class Argument<T> : IArgument, IRejectedValueArgument
{
    public Argument(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            throw new ArgumentException($"'{nameof(name)}' cannot be null or empty.", nameof(name));
        }

        Name = name;
        Description = name;
        FriendlyName = name;
        IsRequired = true;
        AllowEmptyValue = false;
        HasValue = false;
        _Value = GetDefaultValue();
        Alias = string.Empty;
        OnInitialize();
    }

    /*
    /// <summary>
    /// Constructor. Create an argument with description but no value.
    /// </summary>
    /// <param name="name">Name of the argument</param>
    /// <param name="description">Human readable for the argument</param>
    /// /// <param name="friendlyName">Human readable namefor the argument</param>
    /// <param name="isRequired">Is this argument required</param>
    /// <param name="allowEmptyValue">Are empty values considered valid?</param>
    public Argument(string name, string description, string friendlyName, bool isRequired, bool allowEmptyValue)
    {
        if (string.IsNullOrEmpty(name))
        {
            throw new ArgumentException($"'{nameof(name)}' cannot be null or empty.", nameof(name));
        }

        if (string.IsNullOrEmpty(description))
        {
            throw new ArgumentException($"'{nameof(description)}' cannot be null or empty.", nameof(description));
        }

        if (string.IsNullOrEmpty(friendlyName) == true)
        {
            FriendlyName = name;
        }
        else
        {
            FriendlyName = friendlyName;
        }

        Name = name;
        Description = description;
        IsRequired = isRequired;
        AllowEmptyValue = allowEmptyValue;

        _Value = GetDefaultValue();

        OnInitialize();
    }
    */

    /// <summary>
    /// Template method for adding logic at the end of the initialization process
    /// </summary>
    protected virtual void OnInitialize()
    {

    }

    /// <summary>
    /// Get the default value for this argument for this data type
    /// </summary>
    /// <returns></returns>
    protected abstract T GetDefaultValue();

    /// <summary>
    /// Human readable description of this argument
    /// </summary>
    public string Description { get; set; }
    
    /// <summary>
    /// Human readable friendly name for this argument
    /// </summary>
    public string FriendlyName { get; set; }

    private T _Value;

    /// <summary>
    /// Text that was supplied for this argument but could not be converted. Setting a usable
    /// value clears it.
    /// </summary>
    private string? _RejectedValue;

    string? IRejectedValueArgument.RejectedValue => _RejectedValue;

    void IRejectedValueArgument.SetValueOrReject(string input)
    {
        if (TrySetValue(input) == false)
        {
            _RejectedValue = input ?? string.Empty;
        }
    }

    /// <summary>
    /// The value of this argument
    /// </summary>
    public T Value
    {
        get
        {
            return _Value;
        }
        set
        {
            _Value = value;
            HasValue = true;
            _RejectedValue = null;
        }
    }

    string IArgument.Value { get => Value?.ToString() ?? string.Empty; }

    /// <summary>
    /// The explicit default value for this argument as configured by WithDefaultValue().
    /// Never changed by values supplied on the command line or from configuration.
    /// </summary>
    public string DefaultValue { get; private set; } = string.Empty;

    /// <summary>
    /// Returns true when an explicit default value has been configured. This is false
    /// for the implicit type default that every argument starts with.
    /// </summary>
    public bool HasDefaultValue { get; private set; }

    /// <summary>
    /// Try to set the value for this argument
    /// </summary>
    /// <param name="input">String representation of the argument value</param>
    /// <returns>True if the value could be converted to the argument's data type and the value was set</returns>
    public abstract bool TrySetValue(string input);

    /// <summary>
    /// Records an explicit default value for this argument and applies it as the current
    /// value. If the value cannot be converted to the argument's data type then nothing
    /// is recorded and the argument is left untouched.
    /// </summary>
    /// <param name="input">String representation of the default value</param>
    /// <returns>True if the default value was valid and was recorded</returns>
    public bool TrySetDefaultValue(string input)
    {
        if (TrySetValue(input) == false)
        {
            return false;
        }

        DefaultValue = input;
        HasDefaultValue = true;

        return true;
    }

    /// <summary>
    /// Does this argument have a value?
    /// </summary>
    public bool HasValue { get; private set; }
    
    /// <summary>
    /// The name of the argument when used on the command line
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    /// The alternate name of the argument when used on the command line
    /// </summary>
    public string Alias { get; set; }

    /// <summary>
    /// Returns true if a command name alias is set
    /// </summary>
    public bool HasAlias
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Alias) == true)
            {
                return false;
            }
            else
            {
                if (Name != Alias)
                {
                    return true;
                }
                else
                {
                    return false;
                }
            }
        }
    }

    /// <summary>
    /// Should this value come from an unnamed argument on the command line?
    /// If yes, the Alias value will be the POSITION_x.
    /// </summary>
    public bool IsPositionalSource { get; set; }

    /// <summary>
    /// Should this value come from configuration instead of command line?
    /// The value can still be overridden via command line.
    /// </summary>
    public bool IsFromConfig { get; set; }

    /// <summary>
    /// Is this argument required to have a value in order to be valid?
    /// </summary>
    public bool IsRequired { get; set; }
    
    /// <summary>
    /// Data type for this argument
    /// </summary>
    public abstract ArgumentDataType DataType { get; }
    
    /// <summary>
    /// Is an empty value valid? This is more helpful for boolean arguments
    /// when the existence of the argument on the command line call
    /// indicates that something should be done.
    /// </summary>
    public bool AllowEmptyValue { get; set; }

    /// <summary>
    /// List of valid values for this argument. Empty array means any value is accepted.
    /// When non-empty, the argument value must match one of these values (case-insensitive).
    /// </summary>
    /// <remarks>
    /// Allowed values are a string argument feature -- StringArgument is the only argument
    /// type that overrides this and the only one whose Validate() enforces the list. Setting
    /// it on any other argument type throws rather than being quietly ignored, because an
    /// ignored list still travels in the --json schema and cmdui would render a dropdown that
    /// nothing enforces.
    /// </remarks>
    /// <exception cref="InvalidOperationException">Thrown when set on an argument type that
    /// does not support allowed values.</exception>
    public virtual string[] AllowedValues
    {
        get => [];
        set => throw new InvalidOperationException(
            $"Allowed values are only supported on string arguments. " +
            $"Argument '{Name}' is a {DataType} argument.");
    }

    /// <summary>
    /// Validate this argument according to the configuration.
    /// </summary>
    /// <returns>True if the argument is valid</returns>
    public virtual bool Validate()
    {
        if (_RejectedValue is not null)
        {
            // something was supplied and it was not usable, which is a mistake to report
            // whether or not the argument is required
            return false;
        }
        else if (IsRequired == false)
        {
            return true;
        }
        else
        {
            return HasValue;
        }
    }
}