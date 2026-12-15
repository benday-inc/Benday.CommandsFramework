using System.Diagnostics;
using Benday.CommandsFramework.CmdUi.Models;

namespace Benday.CommandsFramework.CmdUi.Services;

public class CommandExecutionService
{
    private readonly AppState _appState;
    private readonly ToolSchemaService _schemaService;

    public CommandExecutionService(AppState appState, ToolSchemaService schemaService)
    {
        _appState = appState;
        _schemaService = schemaService;
    }

    public async Task<CommandExecutionResult> ExecuteCommandAsync(
        string toolName,
        ToolCommandInfo command,
        Dictionary<string, string> values)
    {
        // which syntax to build depends on the tool, not on cmdui: a tool built against an
        // older framework only understands the slash form. The schema says which, and the
        // schema service has it cached from the probe that produced these arguments.
        var schema = await _schemaService.GetSchemaDocumentAsync(toolName);

        var argList = BuildArgumentList(command, values, schema.AcceptsPosixSyntax);
        var commandLine = $"{toolName} {string.Join(" ", argList)}";

        var psi = new ProcessStartInfo
        {
            FileName = toolName,
            WorkingDirectory = _appState.WorkingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        foreach (var arg in argList)
        {
            psi.ArgumentList.Add(arg);
        }

        using var process = new Process { StartInfo = psi };
        process.Start();

        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();

        await Task.WhenAll(stdoutTask, stderrTask);
        await process.WaitForExitAsync();

        return new CommandExecutionResult
        {
            StandardOutput = await stdoutTask,
            StandardError = await stderrTask,
            ExitCode = process.ExitCode,
            CommandLine = commandLine,
            ExecutedAt = DateTime.Now
        };
    }

    /// <summary>
    /// An argument name as the target tool expects it to be typed.
    /// </summary>
    private static string FormatName(string name, bool posix) =>
        posix == true ? $"--{name}" : $"/{name}";

    /// <summary>
    /// An argument name and value in a single token, so it survives being passed as one
    /// element of ProcessStartInfo.ArgumentList.
    /// </summary>
    private static string FormatNameValue(string name, string value, bool posix) =>
        posix == true ? $"--{name}={value}" : $"/{name}:{value}";

    /// <summary>
    /// Builds the command line for the values entered in a form.
    /// </summary>
    /// <remarks>
    /// Only what was entered is sent. A default is left for the tool to apply, because the
    /// command line beats saved configuration: sending a default nobody typed would override
    /// a saved value, and cmdui has no way of knowing that there is one.
    /// </remarks>
    /// <param name="command">The command to run</param>
    /// <param name="values">What was entered, by argument name. Blank means not entered.</param>
    /// <param name="posix">Whether the tool accepts the POSIX argument syntax</param>
    public static List<string> BuildArgumentList(
        ToolCommandInfo command,
        IReadOnlyDictionary<string, string> values,
        bool posix)
    {
        // a command in a group is typed as more than one word, and the tool reads words
        var result = command.PathAsString
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .ToList();

        var sentByPosition = new HashSet<string>();

        // Positional arguments first, sorted by alias (POSITION_1, POSITION_2, etc.).
        // Positions count the values actually supplied, so once one is blank everything after
        // it has to be sent by name or the tool reads it into the wrong argument.
        foreach (var arg in command.Arguments
            .Where(a => a.IsPositionalSource)
            .OrderBy(a => a.Alias.Length)
            .ThenBy(a => a.Alias, StringComparer.OrdinalIgnoreCase))
        {
            var value = GetEnteredValue(arg, values);

            if (value.Length == 0)
            {
                break;
            }

            result.Add(value);
            sentByPosition.Add(arg.Name);
        }

        foreach (var arg in command.Arguments.Where(a => !sentByPosition.Contains(a.Name)))
        {
            var value = GetEnteredValue(arg, values);

            if (value.Length == 0)
            {
                continue;
            }

            if (arg.IsBoolean == true && arg.AllowEmptyValue == true && value == "true")
            {
                // Flag-style: presence means true
                result.Add(FormatName(arg.Name, posix));
            }
            else
            {
                result.Add(FormatNameValue(arg.Name, value, posix));
            }
        }

        return result;
    }

    private static string GetEnteredValue(
        ToolArgumentInfo arg, IReadOnlyDictionary<string, string> values)
    {
        return values.TryGetValue(arg.Name, out var value) == true && value is not null
            ? value
            : string.Empty;
    }

    /// <summary>
    /// The argument values a command alias supplies, as they would be typed.
    /// </summary>
    public static string FormatAliasArguments(ToolCommandAliasInfo alias, bool posix)
    {
        return string.Join(" ", alias.Arguments.Select(
            x => string.IsNullOrEmpty(x.Value) == true
                ? FormatName(x.Key, posix)
                : FormatNameValue(x.Key, x.Value, posix)));
    }
}
