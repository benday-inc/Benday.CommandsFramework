using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using Microsoft.Extensions.DependencyInjection;

namespace Benday.CommandsFramework;

/// <summary>
/// Base class for all command implementations
/// </summary>
public abstract class CommandBase : IDisposable
{
    private readonly CommandExecutionInfo _Info;
    protected readonly ITextOutputProvider _OutputProvider;
    private ArgumentCollection _Arguments;
    private bool _HaveValuesBeenSet = false;
    private IServiceScope? _ServiceScope;
    private bool _OwnsServiceScope;
    private bool _IsDisposed;

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="info">Execution information for the requested command</param>
    /// <param name="outputProvider">Output provider</param>
    /// <exception cref="ArgumentNullException"></exception>
    public CommandBase(CommandExecutionInfo info, ITextOutputProvider outputProvider)
    {
        if (outputProvider is null)
        {
            throw new ArgumentNullException(nameof(outputProvider));
        }

        _Info = info ?? throw new ArgumentNullException(nameof(info));
        _OutputProvider = outputProvider;
        _Arguments = GetArguments();
    }

    /// <summary>
    /// Gives this command a dependency injection scope to resolve services from.
    /// </summary>
    /// <remarks>
    /// The scope belongs to whoever created the command. A command run from the command line
    /// gets its own and disposes it when it is disposed; a command run by another command
    /// shares the caller's, because a call chain that is logically one operation should see
    /// one set of scoped services. Before this, every command created its own scope lazily
    /// and nothing ever disposed it -- harmless in a one shot CLI and a real leak in a host
    /// that runs many commands in one process.
    /// </remarks>
    /// <param name="scope">Scope to use</param>
    /// <param name="ownsScope">True when disposing this command should dispose the scope</param>
    internal void SetServiceScope(IServiceScope scope, bool ownsScope)
    {
        _ServiceScope = scope;
        _OwnsServiceScope = ownsScope;
    }

    /// <summary>
    /// The dependency injection scope this command resolves services from. Created on first
    /// use when nobody handed one in, which is what happens when a command is constructed
    /// directly rather than through the framework.
    /// </summary>
    private IServiceScope Scope
    {
        get
        {
            if (_ServiceScope is null)
            {
                _ServiceScope = CommandFrameworkUtilities
                    .GetServiceProvider(ExecutionInfo.Options)
                    .CreateScope();

                _OwnsServiceScope = true;
            }

            return _ServiceScope;
        }
    }

    /// <summary>
    /// Get a required service instance from the service provider.
    /// </summary>
    /// <remarks>
    /// Prefer declaring the dependency as a constructor parameter -- commands are created
    /// through ActivatorUtilities, so anything registered can be injected. This is the escape
    /// hatch for a service that can only be resolved once the command knows its arguments.
    /// </remarks>
    /// <typeparam name="T">Service type</typeparam>
    /// <returns>The service</returns>
    protected T GetRequiredService<T>() where T : notnull
    {
        try
        {
            return Scope.ServiceProvider.GetRequiredService<T>();
        }
        catch (InvalidOperationException ex)
        {
            // "no service for type X" is the right message when the program registered other
            // things and forgot this one. When it registered nothing at all, the real problem
            // is one level up and saying so saves a hunt.
            var services = ExecutionInfo.Options.ServiceCollection;

            if (services is null || services.Count == 0)
            {
                throw new InvalidOperationException(
                    $"Could not resolve '{typeof(T).Name}' because the service collection was " +
                    "not populated. HINT: check Program.cs", ex);
            }

            throw;
        }
    }

    /// <summary>
    /// Releases the dependency injection scope, when this command owns one.
    /// </summary>
    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (_IsDisposed == true)
        {
            return;
        }

        if (disposing == true && _OwnsServiceScope == true)
        {
            _ServiceScope?.Dispose();
        }

        _ServiceScope = null;
        _IsDisposed = true;
    }

    /// <summary>
    /// Property for accessing the raw execution info for the command
    /// </summary>
    public CommandExecutionInfo ExecutionInfo
    {
        get
        {
            return _Info;
        }
    }

    /// <summary>
    /// Arguments and values for the command. These are the combination of the argument definitions
    /// with the values from the command line. The values are set when the command is executed.
    /// </summary>
    public ArgumentCollection Arguments 
    { 
        get
        {
            return _Arguments; 
        }        
    }

    public string GetArgValueOrRequiredConfigValue(string argumentName, string configValueName)
    {
        string returnValue;

        if (Arguments.HasValue(argumentName) == false)
        {
            returnValue = ExecutionInfo.GetRequiredConfigurationValue(configValueName);
        }
        else
        {
            returnValue = Arguments.GetStringValue(argumentName);
        }

        return returnValue;
    }

    /// <summary>
    /// Get the argument definitions for the command execution. These are used to validate the execution
    /// but do not have any actual values.
    /// </summary>
    /// <returns></returns>
    public virtual ArgumentCollection GetArguments()
    {
        return new();
    }

    /// <summary>
    /// Human readable description of this command
    /// </summary>
    public string Description
    {
        get
        {
            var attribute = 
                Attribute.GetCustomAttribute(GetType(), typeof(CommandAttribute)) as CommandAttribute;

            if (attribute != null)
            {
                return attribute.Description;
            }
            else
            {
                return string.Empty;
            }
        }
    }

    /// <summary>
    /// Is this command running in quiet mode? Quiet mode suppresses the output written
    /// by WriteLine(). It is set by the reserved 'quiet' argument and is applied
    /// automatically to commands that are run by another command.
    /// </summary>
    public bool IsQuietMode
    {
        get
        {
            if (ExecutionInfo.Arguments.TryGetValue(
                CommandFrameworkConstants.CommandArgName_QuietMode, out var value) == false)
            {
                return false;
            }

            // '/quiet' on its own means quiet, as does '/quiet:true'
            if (string.IsNullOrEmpty(value) == true)
            {
                return true;
            }

            return bool.TryParse(value, out var parsed) == false || parsed;
        }
    }

    /// <summary>
    /// Write a message to the output provider. Does nothing in quiet mode.
    /// </summary>
    /// <param name="text">Message to write</param>
    protected virtual void WriteLine(string text)
    {
        if (IsQuietMode == true)
        {
            return;
        }

        _OutputProvider.WriteLine(text);
    }

    /// <summary>
    /// Write a new line to the output provider. Does nothing in quiet mode.
    /// </summary>
    protected virtual void WriteLine()
    {
        if (IsQuietMode == true)
        {
            return;
        }

        _OutputProvider.WriteLine();
    }

    /// <summary>
    /// Write a message to the output provider without a trailing newline. Does nothing in
    /// quiet mode. Use this for a prompt, so that the answer is typed on the same line.
    /// </summary>
    /// <param name="text">Message to write</param>
    protected virtual void Write(string text)
    {
        if (IsQuietMode == true)
        {
            return;
        }

        _OutputProvider.Write(text);
    }

    /// <summary>
    /// Write a line of commentary about the work -- progress, notes, anything that is not
    /// the result this command was asked to produce. Goes to the diagnostic channel, so a
    /// caller redirecting the result never sees it mixed in. Does nothing in quiet mode.
    /// </summary>
    /// <param name="text">Message to write</param>
    protected virtual void WriteStatus(string text)
    {
        if (IsQuietMode == true)
        {
            return;
        }

        _OutputProvider.WriteStatus(text);
    }

    /// <summary>
    /// Write an error message. Goes to the diagnostic channel, and is <b>not</b> suppressed
    /// by quiet mode -- silencing the chatter should never silence a failure.
    /// </summary>
    /// <param name="text">Message to write</param>
    protected virtual void WriteError(string text)
    {
        _OutputProvider.WriteError(text);
    }

    /// <summary>
    /// Write a table to the output provider. Does nothing in quiet mode.
    /// </summary>
    /// <remarks>
    /// On a console this prints what WriteLine(table.ToText()) prints. The difference is for
    /// anything that can do more with rows than print them: written this way, it is handed
    /// the rows.
    /// </remarks>
    /// <param name="table">The table</param>
    protected virtual void WriteTable(DataFormatting.CommandTable table)
    {
        ArgumentNullException.ThrowIfNull(table);

        if (IsQuietMode == true)
        {
            return;
        }

        _OutputProvider.WriteTable(table);
    }

    /// <summary>
    /// Write a table that was built with a TableFormatter. Does nothing in quiet mode.
    /// </summary>
    /// <remarks>
    /// The one line change for a command that already builds one:
    /// WriteLine(table.FormatTable()) becomes WriteTable(table), and what it prints on a
    /// console does not change.
    /// </remarks>
    /// <param name="table">The filled in formatter</param>
    /// <param name="name">What the table is, for something that shows it a title</param>
    protected void WriteTable(DataFormatting.TableFormatter table, string name = "")
    {
        ArgumentNullException.ThrowIfNull(table);

        WriteTable(DataFormatting.CommandTable.FromTableFormatter(table, name));
    }

    private IProgress<CommandProgress>? _Progress;

    /// <summary>
    /// Where this command reports progress. Reports go to the diagnostic channel, so they
    /// survive a caller redirecting the command's result and stay out of it.
    /// </summary>
    /// <remarks>
    /// This is an IProgress&lt;T&gt; so it can be handed to anything that already knows how
    /// to report progress -- including framework and library APIs that take one.
    /// </remarks>
    protected IProgress<CommandProgress> Progress
    {
        get
        {
            _Progress ??= new Progress<CommandProgress>(OnProgressReported);

            return _Progress;
        }
    }

    private void OnProgressReported(CommandProgress progress)
    {
        if (IsQuietMode == true || progress is null)
        {
            return;
        }

        _OutputProvider.ReportProgress(progress);
    }

    /// <summary>
    /// Report progress. Does nothing in quiet mode -- progress is commentary.
    /// </summary>
    /// <param name="message">What the command is doing</param>
    /// <param name="current">How many units are done, when that is known</param>
    /// <param name="total">How many units there are, when that is known</param>
    protected void ReportProgress(string message, int? current = null, int? total = null)
    {
        // reported straight through rather than through the IProgress instance, because
        // Progress<T> posts to the synchronization context and a command that reports and
        // then immediately finishes would race its own output
        OnProgressReported(new CommandProgress(message, current, total));
    }

    /// <summary>
    /// Where this command reads text input from. Comes from the program options, so a test
    /// can hand the command a QueuedTextInputProvider and drive an interactive command
    /// without a console.
    /// </summary>
    protected ITextInputProvider InputProvider
    {
        get
        {
            return ExecutionInfo.Options.InputProvider;
        }
    }

    /// <summary>
    /// Read a line of input.
    /// </summary>
    /// <returns>The line that was read, or null when there is no more input.</returns>
    protected string? ReadLine()
    {
        return InputProvider.ReadLine();
    }

    /// <summary>
    /// Write a prompt and read the answer.
    /// </summary>
    /// <param name="prompt">Prompt to display. Written without a trailing newline, so the
    /// answer is typed on the same line.</param>
    /// <returns>The answer with surrounding whitespace trimmed, or null when there is no
    /// more input.</returns>
    protected string? Prompt(string prompt)
    {
        Write(prompt);

        return ReadLine()?.Trim();
    }

    /// <summary>
    /// Write a prompt and read a yes or no answer.
    /// </summary>
    /// <param name="prompt">Prompt to display, without the "(Y/n)" part -- that is added
    /// from defaultAnswer.</param>
    /// <param name="defaultAnswer">Answer to use when the user presses enter without typing
    /// anything, and when there is no more input.</param>
    /// <returns>True for yes, false for no</returns>
    protected bool PromptForYesNo(string prompt, bool defaultAnswer = true)
    {
        var suffix = defaultAnswer == true ? " (Y/n): " : " (y/N): ";

        var answer = Prompt($"{prompt}{suffix}");

        if (string.IsNullOrWhiteSpace(answer) == true)
        {
            return defaultAnswer;
        }

        return
            string.Equals(answer, "y", StringComparison.OrdinalIgnoreCase) == true ||
            string.Equals(answer, "yes", StringComparison.OrdinalIgnoreCase) == true;
    }

    /// <summary>
    /// Creates another command so that its logic can be reused from inside this command.
    /// The new command shares this command's program options, configuration and output
    /// provider, and runs in quiet mode by default so that it does not write over the
    /// calling command's output.
    /// The command is created but not run -- use ExecuteCommand() or ExecuteCommandAsync()
    /// to create and run it in one step.
    /// </summary>
    /// <typeparam name="T">Type of the command to create</typeparam>
    /// <param name="configureArguments">Callback for populating the arguments for the command</param>
    /// <param name="quiet">Run the command in quiet mode. Defaults to true.</param>
    /// <returns>The new command instance</returns>
    /// <exception cref="KnownException">Thrown when the command type cannot be used</exception>
    protected T CreateCommand<T>(
        Action<CommandArgumentValues>? configureArguments = null,
        bool quiet = true) where T : CommandBase
    {
        var commandType = typeof(T);

        if (ExecutionInfo.NestingDepth >= CommandFrameworkConstants.MaxCommandNestingDepth)
        {
            throw new KnownException(
                $"Commands are nested more than {CommandFrameworkConstants.MaxCommandNestingDepth} " +
                $"levels deep while trying to create '{commandType.Name}'. " +
                "This usually means two commands are calling each other in a loop.");
        }

        var attribute =
            Attribute.GetCustomAttribute(commandType, typeof(CommandAttribute)) as CommandAttribute;

        if (attribute is null)
        {
            throw new KnownException(
                $"Type '{commandType.Name}' does not have a CommandAttribute so it cannot be run as a command.");
        }

        var values = new CommandArgumentValues();

        configureArguments?.Invoke(values);

        var arguments = values.Values;

        if (quiet == true)
        {
            arguments.TryAdd(CommandFrameworkConstants.CommandArgName_QuietMode, "true");
        }

        var info = new CommandExecutionInfo
        {
            // the group is part of the command name, so a grouped command that is run from
            // another command gets the same name it would get from the command line
            Request = new CommandCallRequest(
                CommandRegistration.GetPathAsString(attribute), arguments),
            Options = ExecutionInfo.Options,
            NestingDepth = ExecutionInfo.NestingDepth + 1
        };

        if (ExecutionInfo.HasConfiguration == true)
        {
            info.Configuration = ExecutionInfo.Configuration;
        }

        // the calling command's output provider is passed along rather than the one from
        // the program options so that output from the command that gets run lands
        // wherever the calling command's output is going
        var instance = ActivatorUtilities.CreateInstance(
            Scope.ServiceProvider, commandType, info, _OutputProvider);

        if (instance is not T returnValue)
        {
            throw new KnownException($"Could not create an instance of command type '{commandType.Name}'.");
        }

        // the command being called shares this command's scope and does not own it. A call
        // chain that is logically one operation should see one set of scoped services, and
        // giving the child its own scope made them inconsistent across the chain.
        returnValue.SetServiceScope(Scope, false);

        return returnValue;
    }

    /// <summary>
    /// Creates another command, validates it, and runs it. The command instance is
    /// returned so that results can be read back off it.
    /// Unlike running a command from the command line, a validation failure here throws
    /// rather than printing the usage information, because the calling command needs to
    /// know that the command did not run.
    /// </summary>
    /// <remarks>
    /// This used to save and restore Environment.ExitCode around the call, so that a command
    /// run by another command could not decide the exit code of the process. Commands return
    /// a CommandResult now and nothing here touches the process exit code, so there is
    /// nothing to contain.
    /// </remarks>
    /// <typeparam name="T">Type of the command to run</typeparam>
    /// <param name="configureArguments">Callback for populating the arguments for the command</param>
    /// <param name="quiet">Run the command in quiet mode. Defaults to true.</param>
    /// <param name="cancellationToken">Cancels the command being run</param>
    /// <returns>The command instance after it has run</returns>
    /// <exception cref="KnownException">Thrown when the arguments for the command are not valid</exception>
    protected async Task<T> ExecuteCommandAsync<T>(
        Action<CommandArgumentValues>? configureArguments = null,
        bool quiet = true,
        CancellationToken cancellationToken = default) where T : Command
    {
        var command = CreateCommand<T>(configureArguments, quiet);

        ThrowOnValidationFailure(command);

        await command.ExecuteAsync(cancellationToken);

        return command;
    }

    private static void ThrowOnValidationFailure(CommandBase command)
    {
        var failures = command.Validate();

        if (failures.Count == 0)
        {
            return;
        }

        throw new KnownException(
            $"Could not run command '{command.ExecutionInfo.CommandName}'. " +
            $"{string.Join(" ", failures.Select(x => x.Message))}");
    }

    /// <summary>
    /// Displays the command usage description
    /// </summary>
    protected virtual void DisplayUsage()
    {
        var builder = new StringBuilder();

        DisplayUsage(builder);

        _OutputProvider.WriteLine(builder.ToString());
    }

    private string GetKeyString(IArgument arg)
    {
        if (arg.IsPositionalSource == true)
        {
            if (arg.IsRequired == true)
            {
                return $"{{{arg.Name}:{arg.DataType}}}";
            }
            else
            {
                return $"[{{{arg.Name}:{arg.DataType}}}]";
            }
        }
        else
        {
            var syntax = ExecutionInfo.Options.ArgumentSyntax;

            // a boolean flag that allows an empty value is typed on its own, so showing it
            // with a value would be telling the user to type something the parser does not
            // want
            var key = arg.DataType == ArgumentDataType.Boolean && arg.AllowEmptyValue == true
                ? syntax.FormatName(arg.Name)
                : syntax.FormatNameValue(arg.Name, $"<{arg.DataType}>");

            if (arg.IsRequired == true)
            {
                return key;
            }
            else
            {
                return $"[{key}]";
            }
        }
        
    }

    /// <summary>
    /// Adds the command usage description to the provided string builder
    /// </summary>
    /// <param name="builder">StringBuilder instance</param>
    protected void DisplayUsage(StringBuilder builder)
    {
        builder.AppendLine($"Command name: {ExecutionInfo.CommandName}");

        if (string.IsNullOrWhiteSpace(Description) == false)
        {
            builder.AppendLine(Description);
        }

        // Separate arguments by type
        var commandLineArgs = new List<IArgument>();
        var positionalArgs = new List<IArgument>();
        var configArgs = new List<IArgument>();

        foreach (var key in Arguments.Keys)
        {
            var arg = Arguments[key];

            if (arg.IsFromConfig)
            {
                configArgs.Add(arg);
            }
            else if (arg.IsPositionalSource)
            {
                positionalArgs.Add(arg);
            }
            else
            {
                commandLineArgs.Add(arg);
            }
        }

        int longestNameLength;

        if (Arguments.Count < 1)
        {
            longestNameLength = 0;
        }
        else
        {
            longestNameLength = Arguments.Keys.Max(x =>
                    {
                        return GetKeyString(Arguments[x]).Length;
                    });
        }

        // the output provider knows where the output is going; the console window is not
        // always the right answer
        var consoleWidth = _OutputProvider.Width;

        var separator = " - ";
        int argNameColumnWidth = (longestNameLength + separator.Length);

        // Always display USAGE section with command name
        builder.AppendLine("** USAGE **");
        builder.AppendLine(ExecutionInfo.CommandName);

        // Display command line arguments
        foreach (var arg in commandLineArgs)
        {
            DisplayArgumentUsage(builder, arg, longestNameLength, separator, consoleWidth, argNameColumnWidth);
        }

        // Display positional arguments
        if (positionalArgs.Count > 0)
        {
            var argsSortedByPosition = positionalArgs.OrderBy(a => a.Alias);

            foreach (var arg in argsSortedByPosition)
            {
                DisplayArgumentUsage(builder, arg, longestNameLength, separator, consoleWidth, argNameColumnWidth);
            }
        }

        // Display configuration arguments in separate section
        if (configArgs.Count > 0)
        {
            builder.AppendLine();
            builder.AppendLine("** CONFIGURATION **");
            builder.AppendLine("(set via 'set-configuration', can override via command line)");

            foreach (var arg in configArgs)
            {
                DisplayArgumentUsage(builder, arg, longestNameLength, separator, consoleWidth, argNameColumnWidth);
            }
        }

        DisplayRules(builder, consoleWidth);

        DisplayReservedKeywords(builder, consoleWidth);
    }

    /// <summary>
    /// Adds the rules about combinations of arguments to the usage output. They are not
    /// visible on any single argument, so without this the only way to discover them is to
    /// get one wrong.
    /// </summary>
    private void DisplayRules(StringBuilder builder, int consoleWidth)
    {
        if (Arguments.Rules.Count == 0)
        {
            return;
        }

        builder.AppendLine();
        builder.AppendLine("** RULES **");

        foreach (var rule in Arguments.Rules)
        {
            builder.AppendWrappedValue(rule.Describe(), consoleWidth, 0);
            builder.AppendLine();
        }
    }

    /// <summary>
    /// Adds the framework's own reserved names to the usage output. They are not part of any
    /// command's argument list, so without this nothing ever tells anyone they exist.
    /// </summary>
    private void DisplayReservedKeywords(StringBuilder builder, int consoleWidth)
    {
        var keywords = ReservedKeywords.ForCommands;

        if (keywords.Count == 0)
        {
            return;
        }

        var syntax = ExecutionInfo.Options.ArgumentSyntax;

        var separator = " - ";
        var longestNameLength = keywords.Max(x => x.GetDisplayName(syntax).Length);
        var nameColumnWidth = longestNameLength + separator.Length;

        builder.AppendLine();
        builder.AppendLine("** ALSO AVAILABLE **");
        builder.AppendLine("(these work on any command)");

        foreach (var keyword in keywords)
        {
            builder.Append(LineWrapUtilities.GetValueWithPadding(
                keyword.GetDisplayName(syntax), longestNameLength));
            builder.Append(separator);
            builder.AppendWrappedValue(keyword.Description, consoleWidth, nameColumnWidth);
            builder.AppendLine();
        }
    }

    /// <summary>
    /// Displays a single argument's usage information
    /// </summary>
    private void DisplayArgumentUsage(
        StringBuilder builder,
        IArgument arg,
        int longestNameLength,
        string separator,
        int consoleWidth,
        int argNameColumnWidth)
    {
        if (arg.Name == arg.Description || string.IsNullOrEmpty(arg.Description) == true)
        {
            // description has an empty value or the value is the same as the arg name
            builder.AppendWithPadding(GetKeyString(arg), longestNameLength);
            builder.AppendLine();
        }
        else
        {
            // description has an actual value
            var paddedKeyString = LineWrapUtilities.GetValueWithPadding(
                GetKeyString(arg), longestNameLength);

            builder.Append(paddedKeyString);
            builder.Append(separator);
            builder.AppendWrappedValue(arg.Description,
                consoleWidth, argNameColumnWidth);

            builder.AppendLine();
        }

        DisplayArgumentAllowedValues(builder, arg, consoleWidth, argNameColumnWidth);
        DisplayArgumentDefaultValue(builder, arg, consoleWidth, argNameColumnWidth);
    }

    /// <summary>
    /// Adds the '(allowed: a, b, c)' line for an argument that only accepts a fixed list of
    /// values. The line is indented to align with the description column.
    /// </summary>
    private void DisplayArgumentAllowedValues(
        StringBuilder builder,
        IArgument arg,
        int consoleWidth,
        int argNameColumnWidth)
    {
        if (arg.AllowedValues.Length == 0)
        {
            return;
        }

        builder.Append(' ', argNameColumnWidth);
        builder.AppendWrappedValue($"(allowed: {string.Join(", ", arg.AllowedValues)})",
            consoleWidth, argNameColumnWidth);

        builder.AppendLine();
    }

    /// <summary>
    /// Adds the '(default: value)' line for an argument that has an explicitly configured
    /// default value. The line is indented to align with the description column.
    /// </summary>
    private void DisplayArgumentDefaultValue(
        StringBuilder builder,
        IArgument arg,
        int consoleWidth,
        int argNameColumnWidth)
    {
        if (arg.HasDefaultValue == false)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(arg.DefaultValue) == true)
        {
            // nothing worth showing for an empty default
            return;
        }

        builder.Append(' ', argNameColumnWidth);
        builder.AppendWrappedValue($"(default: {arg.DefaultValue})",
            consoleWidth, argNameColumnWidth);

        builder.AppendLine();
    }

    /// <summary>
    /// Creates and displays the validation summary when there are failed argument validations
    /// </summary>
    /// <param name="invalidArguments">Collection of invalid arguments</param>
    protected virtual void DisplayValidationSummary(List<ValidationFailure> failures)
    {
        if (failures.Count == 1)
        {
            _OutputProvider.WriteLine("** INVALID ARGUMENT **");
        }
        else if (failures.Count > 1)
        {
            _OutputProvider.WriteLine("** INVALID ARGUMENTS **");
        }

        foreach (var failure in failures)
        {
            _OutputProvider.WriteLine(failure.Message);
        }
    }

    /// <summary>
    /// Checks the command's arguments as they currently stand and reports what is wrong with
    /// them, without running the command.
    /// </summary>
    /// <remarks>
    /// Validate() is protected because a command validates itself as part of running, and
    /// nothing outside had a reason to ask. A user interface does: it fills the arguments in
    /// a field at a time and has to say what is wrong before anything runs. This is that
    /// question asked from outside, and it is a wrapper rather than a widening of Validate()
    /// so that a tool overriding Validate() as protected still compiles.
    ///
    /// Calling this repeatedly is safe and is the point. The first call applies configuration
    /// values and command line values on top of the argument definitions; after that
    /// SetValuesFromExecutionInfo() is a no-op, so values set through the arguments
    /// themselves are not overwritten by later calls.
    /// </remarks>
    /// <returns>What is wrong with the arguments, empty when nothing is</returns>
    public List<ValidationFailure> ValidateArguments()
    {
        return Validate();
    }

    /// <summary>
    /// Validate the arguments provided using the required argument definition for the
    /// command.
    /// </summary>
    /// <returns>List of invalid arguments</returns>
    protected virtual List<ValidationFailure> Validate()
    {
        var returnValue = new List<ValidationFailure>();

        SetValuesFromExecutionInfo();

        // a value that can be found is a last resort, after the command line, the alias
        // presets, configuration and the default value have all had their say
        returnValue.AddRange(DiscoverMissingValues());

        foreach (var key in Arguments.Keys)
        {
            var temp = Arguments[key];

            if (temp != null && temp.Validate() == false)
            {
                // an argument that reads from stored configuration gets a message that says
                // how to store it, rather than the generic one
                returnValue.Add(
                    temp.IsFromConfig == true && temp.HasValue == false &&
                        temp is not IRejectedValueArgument { RejectedValue: not null }
                        ? ValidationFailure.ForMissingConfiguration(
                            temp, CommandFrameworkConstants.CommandName_SetConfig,
                            ExecutionInfo.Options.ArgumentSyntax)
                        : ValidationFailure.ForArgument(temp));
            }
        }

        // Only validate unknown arguments if strict validation is enabled
        if (ExecutionInfo.Options.StrictArgumentValidation)
        {
            foreach (var unknownKey in Arguments.UnrecognizedKeys)
            {
                returnValue.Add(ValidationFailure.ForUnknownArgument(unknownKey));
            }
        }

        // rules are checked last: a rule about the combination of values has nothing useful
        // to say while individual values are still invalid
        if (returnValue.Count == 0)
        {
            foreach (var rule in Arguments.Rules)
            {
                var problem = rule.Check(Arguments);

                if (problem is not null)
                {
                    returnValue.Add(ValidationFailure.ForRule(rule, problem));
                }
            }
        }

        return returnValue;
    }

    /// <summary>
    /// Fills in the arguments that can be found by searching rather than supplied, and
    /// reports the ones where the search did not turn up exactly one match.
    /// </summary>
    /// <remarks>
    /// This runs at validation time rather than when the arguments are declared, so that
    /// --json does not glob the disk once per command in the tool every time anything asks
    /// for the schema.
    /// </remarks>
    private List<ValidationFailure> DiscoverMissingValues()
    {
        var returnValue = new List<ValidationFailure>();

        foreach (var key in Arguments.Keys)
        {
            var argument = Arguments[key];

            if (argument.IsDiscoverable == false || argument.HasValue == true)
            {
                continue;
            }

            var directory = string.IsNullOrWhiteSpace(argument.DiscoveryDirectory)
                ? Environment.CurrentDirectory
                : argument.DiscoveryDirectory;

            var searchOption = argument.DiscoveryIsRecursive
                ? SearchOption.AllDirectories
                : SearchOption.TopDirectoryOnly;

            var matches = FindMatches(argument, directory, searchOption);

            if (matches.Count == 1)
            {
                argument.TrySetValue(matches[0]);

                continue;
            }

            // an optional argument that finds nothing is simply not supplied. Only a required
            // one turns an unsuccessful search into a failure.
            if (matches.Count == 0 && argument.IsRequired == false)
            {
                continue;
            }

            var example = ExecutionInfo.Options.ArgumentSyntax.FormatNameValue(
                argument.Name, "value");

            var what = argument.PathType == ArgumentPathType.Directory ? "directories" : "files";

            var message = matches.Count == 0
                ? $"{argument.Name} was not supplied and no {what} matching " +
                    $"'{argument.DiscoveryPattern}' were found in {directory}. " +
                    $"Supply it with {example}."
                : $"{argument.Name} was not supplied and {matches.Count} {what} match " +
                    $"'{argument.DiscoveryPattern}' in {directory}: " +
                    $"{string.Join(", ", matches.Select(Path.GetFileName))}. " +
                    $"Supply it with {example} to choose one.";

            returnValue.Add(ValidationFailure.ForDiscovery(argument, message));
        }

        return returnValue;
    }

    private static List<string> FindMatches(
        IArgument argument, string directory, SearchOption searchOption)
    {
        if (Directory.Exists(directory) == false)
        {
            return [];
        }

        try
        {
            var matches = argument.PathType == ArgumentPathType.Directory
                ? Directory.GetDirectories(directory, argument.DiscoveryPattern, searchOption)
                : Directory.GetFiles(directory, argument.DiscoveryPattern, searchOption);

            return [.. matches.Order(StringComparer.OrdinalIgnoreCase)];
        }
        catch (UnauthorizedAccessException)
        {
            // an unreadable directory is the same as one with nothing in it as far as
            // finding a value goes
            return [];
        }
    }

    /// <summary>
    /// Reads the arguments from the execution info and
    /// sets the values on to the argument definitions for the command.
    /// For arguments marked with FromConfig(), values are loaded from
    /// configuration with command line taking precedence.
    /// </summary>
    protected virtual void SetValuesFromExecutionInfo()
    {
        if (_HaveValuesBeenSet == false)
        {
            // First, set values from config for FromConfig arguments
            SetValuesFromConfig();

            // Then set values from command line (overrides config values)
            Arguments.SetValues(_Info.Arguments);

            _HaveValuesBeenSet = true;
        }
    }

    /// <summary>
    /// Sets values from configuration for arguments marked with FromConfig().
    /// </summary>
    private void SetValuesFromConfig()
    {
        if (!_Info.HasConfiguration)
        {
            return;
        }

        var config = _Info.Configuration;

        foreach (var key in Arguments.Keys)
        {
            var arg = Arguments[key];

            // a default is already sitting in the argument by the time this runs, and stored
            // configuration beats a default
            if (arg.IsFromConfig && (!arg.HasValue || arg.HasDefaultValue))
            {
                if (config.HasValue(arg.Name))
                {
                    var configValue = config.GetValue(arg.Name);
                    ArgumentCollection.SetValueOrReject(arg, configValue);
                }
            }
        }
    }
}
