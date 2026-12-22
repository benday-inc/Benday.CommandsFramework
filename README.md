# Benday.CommandsFramework

A .NET framework for building command-line interface (CLI) utilities. Define named commands with typed, validated arguments using a fluent API, and wire up dependency injection and configuration with minimal boilerplate.

[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT)

| Package | Version | Downloads |
|---------|---------|-----------|
| [Benday.CommandsFramework](https://www.nuget.org/packages/Benday.CommandsFramework/) | [![NuGet](https://img.shields.io/nuget/v/Benday.CommandsFramework.svg)](https://www.nuget.org/packages/Benday.CommandsFramework/) | [![NuGet Downloads](https://img.shields.io/nuget/dt/Benday.CommandsFramework.svg)](https://www.nuget.org/packages/Benday.CommandsFramework/) |
| [Benday.CommandsFramework.Tui](https://www.nuget.org/packages/Benday.CommandsFramework.Tui/) | [![NuGet](https://img.shields.io/nuget/v/Benday.CommandsFramework.Tui.svg)](https://www.nuget.org/packages/Benday.CommandsFramework.Tui/) | [![NuGet Downloads](https://img.shields.io/nuget/dt/Benday.CommandsFramework.Tui.svg)](https://www.nuget.org/packages/Benday.CommandsFramework.Tui/) |
| [Benday.CommandsFramework.CmdUi](https://www.nuget.org/packages/Benday.CommandsFramework.CmdUi/) | [![NuGet](https://img.shields.io/nuget/v/Benday.CommandsFramework.CmdUi.svg)](https://www.nuget.org/packages/Benday.CommandsFramework.CmdUi/) | [![NuGet Downloads](https://img.shields.io/nuget/dt/Benday.CommandsFramework.CmdUi.svg)](https://www.nuget.org/packages/Benday.CommandsFramework.CmdUi/) |

## About

Written by Benjamin Day<br>
Pluralsight Author | Microsoft MVP<br>
https://www.benday.com  
https://www.honestcheetah.com  
info@benday.com

*Got ideas for features you'd like to see? Found a bug?
Let us know by submitting an [issue](https://github.com/benday-inc/Benday.CommandsFramework/issues)*. *Want to contribute? Submit a pull request.*

[Source code](https://github.com/benday-inc/Benday.CommandsFramework)  
[API Documentation](https://benday-inc.github.io/Benday.CommandsFramework/api/Benday.CommandsFramework.html)  
[NuGet Package](https://www.nuget.org/packages/Benday.CommandsFramework/)

## Features

- Named commands with descriptions and categories
- POSIX argument syntax — `--name value`, `--name=value`, `--name:value`, `-n value` and `--flag`
- Typed arguments: `String`, `Boolean`, `Int32`, `DateTime`, `File`, `Directory`
- Fluent argument definition API with required/optional, default values, and allowed values
- Automatic argument parsing and validation
- Built-in `--help` usage display that reports each argument's default value
- Command name aliases, including aliases that supply preset argument values
- Reuse command logic by running one command from inside another
- Dependency injection support
- Configuration from JSON files, environment variables, and custom sources
- Stored per-user configuration, read by arguments marked `FromConfig()`
- Async command support
- `--json` schema output for tooling integration
- `gui` command to launch a web UI via [Benday.CommandsFramework.CmdUi](https://www.nuget.org/packages/Benday.CommandsFramework.CmdUi/)
- `tui` command for an in-process terminal UI via [Benday.CommandsFramework.Tui](https://www.nuget.org/packages/Benday.CommandsFramework.Tui/)

## Table of Contents

- [Installation](#installation)
- [Getting Started](#getting-started)
  - [1. Create a Command](#1-create-a-command)
  - [2. Set Up Program.cs](#2-set-up-programcs)
  - [3. Run It](#3-run-it)
- [Argument Types](#argument-types)
  - [Argument Syntax](#argument-syntax)
  - [More Argument Options](#more-argument-options)
- [Argument Reference](https://github.com/benday-inc/Benday.CommandsFramework/blob/main/ARGUMENTS.md) (separate document)
- [Command Aliases](#command-aliases)
  - [Short Names](#short-names)
  - [Aliases That Supply Argument Values](#aliases-that-supply-argument-values)
- [Reusing Command Logic](#reusing-command-logic)
- [Configuration](#configuration)
  - [Stored Configuration](#stored-configuration)
  - [Application Settings](#application-settings)
  - [Configuration Reference](https://github.com/benday-inc/Benday.CommandsFramework/blob/main/CONFIGURATION.md) (separate document)
- [Dependency Injection](#dependency-injection)
- [Async Commands](#async-commands)
- [CommandsApp Builder Reference](#commandsapp-builder-reference)
- [Multi-level Commands](#multi-level-commands)
- [Output Channels](#output-channels)
- [Reporting Progress](#reporting-progress)
- [Prompting for Input](#prompting-for-input)
- [Shell Completion](#shell-completion)
- [Terminal UI](#terminal-ui)
- [Data Formatting Utilities](#data-formatting-utilities)
  - [TableFormatter](#tableformatter)
  - [CommandTable](#commandtable)
  - [Row actions](#row-actions)
  - [CsvReader](#csvreader)
  - [CsvWriter](#csvwriter)
- [Built-in Keywords](#built-in-keywords)
- [About](#about)

## Installation

```bash
dotnet add package Benday.CommandsFramework
```

## Getting Started

### 1. Create a Command

Commands inherit from `Command` (or `DependencyInjectionCommand` when they need dependency injection). Use the `[Command]` attribute to define the command name and description.

There is one base class. A command whose work is sequential returns `Task.CompletedTask`; anything that touches the network needs an async environment anyway.

```csharp
using Benday.CommandsFramework;

[Command(Name = "greet",
    Description = "Says hello to someone",
    Category = "Demo")]
public class GreetCommand : Command
{
    public GreetCommand(CommandExecutionInfo info, ITextOutputProvider outputProvider)
        : base(info, outputProvider) { }

    public override ArgumentCollection GetArguments()
    {
        var args = new ArgumentCollection();

        args.AddString("name").AsRequired().WithDescription("Name of the person to greet");
        args.AddBoolean("loud").AsNotRequired().AllowEmptyValue().WithDescription("Greet loudly");

        return args;
    }

    protected override Task OnExecute(CancellationToken cancellationToken)
    {
        var name = Arguments.GetStringValue("name");
        var loud = Arguments.GetBooleanValue("loud");

        var message = $"Hello, {name}!";
        WriteLine(loud ? message.ToUpper() : message);

        return Task.CompletedTask;
    }
}
```

### 2. Set Up Program.cs

The whole of Program.cs can be one line. Commands are discovered in the entry assembly, and
the application name, version and website come from that assembly's own metadata.

```csharp
using Benday.CommandsFramework;

return await CommandsApp.RunAsync(args);
```

`RunAsync` returns the exit code and also sets `Environment.ExitCode`, so a
`static async Task<int> Main` works either way.

When your commands live in a different assembly than the executable, name any type from that
assembly:

```csharp
await CommandsApp.RunAsync<GreetCommand>(args);
```

Use the `CommandsApp` builder when you need to configure anything — dependency injection,
configuration sources, or how usage is displayed. Pass any command type from your assembly to
`Create<T>()` — the framework discovers all `[Command]`-attributed classes in that assembly.

```csharp
using Benday.CommandsFramework;

return await CommandsApp
    .Create<GreetCommand>(args)
    .WithAppInfo("My CLI Tool", "https://www.example.com")
    .WithVersionFromAssembly()
    .RunAsync();
```

`Create(args)` with no type argument does the same thing using the entry assembly, and
`WithAppInfoFromAssembly()` fills in whichever of name, version and website you have not set
yourself. A value that is never set is simply left out of the usage header rather than printing
as a blank line.

### 3. Run It

```bash
dotnet run -- greet --name World
# Output: Hello, World!

dotnet run -- greet --name World --loud
# Output: HELLO, WORLD!

dotnet run -- greet --help
# Output: Usage information for the greet command
```

## Argument Types

Define arguments using the fluent API in `GetArguments()`:

```csharp
public override ArgumentCollection GetArguments()
{
    var args = new ArgumentCollection();

    args.AddString("name").AsRequired().WithDescription("Your name");
    args.AddInt32("count").AsRequired().WithDescription("Number of times");
    args.AddBoolean("verbose").AsNotRequired().AllowEmptyValue();
    args.AddDateTime("start-date").AsRequired().WithDescription("Start date");
    args.AddFile("input").AsRequired().WithDescription("Input file path");
    args.AddDirectory("output-dir").AsNotRequired().WithDescription("Output directory");

    // Restrict to specific values
    args.AddString("format").WithAllowedValues("json", "xml", "csv").AsRequired();

    // Set a default value
    args.AddString("env").AsNotRequired().WithDefaultValue("production");

    return args;
}
```

### Argument Syntax

Arguments use the POSIX long option form that git, docker, the dotnet CLI and anything built on
`System.CommandLine` use. A value can be separated from its name by a space, an `=` or a `:` —
all three are equivalent:

```bash
mytool deploy --environment production
mytool deploy --environment=production
mytool deploy --environment:production
```

A boolean argument declared with `AllowEmptyValue()` is a flag, and is typed on its own:

```bash
mytool deploy --verbose
```

An argument alias can be typed with a single dash, which is how you get short options:

```csharp
args.AddString("environment").WithAlias("e");
```

```bash
mytool deploy -e production
mytool deploy -e=production
```

Everything after a bare `--` is a value rather than an option, which is how you pass a value
that starts with a dash:

```bash
mytool commit -- --not-an-option
```

Argument names are matched without regard to case, so `--verbose`, `--Verbose`, and `--VERBOSE`
all reach the same argument. Argument *values* keep their case — only names are
case-insensitive.

#### The deprecated `/name:value` syntax

Before v5.1 the only syntax was `/name:value`, with `/name` for flags. It still parses, and
using it prints a deprecation warning on the diagnostic channel. Select what your tool accepts
with `ArgumentSyntax`:

```csharp
var options = new DefaultProgramOptions
{
    ArgumentSyntax = ArgumentSyntax.Both   // the default
};
```

| Value | Accepts | Renders | Warns |
|---|---|---|---|
| `Both` (default) | POSIX and slash | POSIX | on a slash argument |
| `Posix` | POSIX only | POSIX | n/a |
| `Slash` | slash only | slash | no |

Usage output, shell completion and validation messages all render whichever syntax the program
accepts, so a tool never tells you to type something its parser will reject. Set
`WarnOnDeprecatedArgumentSyntax = false` to keep existing scripts quiet while you migrate them.

The syntax a tool accepts travels in the `--json` schema as `ArgumentSyntax`, which is how
`cmdui` knows how to build a command line for it.

### More Argument Options

The **[Argument Reference](https://github.com/benday-inc/Benday.CommandsFramework/blob/main/ARGUMENTS.md)** covers every option in detail. The common ones:

| To do this | Use |
|---|---|
| [Restrict a value to a fixed list](https://github.com/benday-inc/Benday.CommandsFramework/blob/main/ARGUMENTS.md#allowed-values) | `WithAllowedValues("dev", "prod")`, called right after `AddString()` |
| [Set a default](https://github.com/benday-inc/Benday.CommandsFramework/blob/main/ARGUMENTS.md#default-values) | `WithDefaultValue("production")` |
| [Add a short or second name](https://github.com/benday-inc/Benday.CommandsFramework/blob/main/ARGUMENTS.md#argument-aliases) | `WithAlias("e")` |
| [Read a value by position](https://github.com/benday-inc/Benday.CommandsFramework/blob/main/ARGUMENTS.md#positional-arguments) | `FromPositionalArgument(1)` |
| [Make a boolean a flag](https://github.com/benday-inc/Benday.CommandsFramework/blob/main/ARGUMENTS.md#flags-and-empty-values) | `AllowEmptyValue()` |
| [Require a file or directory to exist](https://github.com/benday-inc/Benday.CommandsFramework/blob/main/ARGUMENTS.md#file-and-directory-existence) | `MustExist()` |
| [Find the one matching file](https://github.com/benday-inc/Benday.CommandsFramework/blob/main/ARGUMENTS.md#finding-a-value-instead-of-asking-for-it) | `DiscoverSingleMatch("*.sln")` |
| [Read from stored configuration](#stored-configuration) | `FromConfig()` |
| [Label a field in cmdui](https://github.com/benday-inc/Benday.CommandsFramework/blob/main/ARGUMENTS.md#descriptions-and-friendly-names) | `WithFriendlyName("API Key")` |
| [Make rules about combinations](https://github.com/benday-inc/Benday.CommandsFramework/blob/main/ARGUMENTS.md#argument-rules) | `args.ExactlyOneOf("token", "windowsauth")` |

Arguments are required unless you call `AsNotRequired()`.

## Command Aliases

### Short Names

Use `Aliases` on the `[Command]` attribute to give a command extra names. This is handy for offering a short form of a long command name:

```csharp
[Command(Name = "generate-project-scaffolding",
    Aliases = new[] { "gps", "scaffold" },
    Description = "Generates project scaffolding")]
public class GenerateScaffoldingCommand : Command
```

```bash
mytool gps            # same as: mytool generate-project-scaffolding
```

Aliases are resolved to the real command name before the command runs, so `ExecutionInfo.CommandName` is always the real name. A real command name always wins over an alias, so an alias can never shadow an actual command. Aliases appear next to the command in the available commands list:

```
generate-project-scaffolding (gps, scaffold) - Generates project scaffolding
```

### Aliases That Supply Argument Values

Use `[CommandAlias]` to create a shortcut for a command that is usually run with the same set of arguments. Each entry is in `name=value` form; an entry with no `=` is treated as a flag style argument:

```csharp
[Command(Name = "deploy", Description = "Deploys a thing to an environment")]
[CommandAlias("deploy-prod", "environment=production", "verbose",
    Description = "Deploy to production with verbose output")]
[CommandAlias("deploy-dev", "environment=development",
    Description = "Deploy to development")]
public class DeployCommand : Command
```

```bash
mytool deploy-prod                          # environment=production, verbose=true
mytool deploy-prod --environment staging     # environment=staging, verbose=true
```

The values are applied as though they had been typed on the command line, so anything actually supplied on the command line wins over them. The full order of precedence is:

**command line → alias → configuration (`FromConfig()`) → default value**

A command can have as many `[CommandAlias]` attributes as you like. They are listed in their own section of the usage output:

```
Command aliases:
deploy-dev  - Deploy to development (deploy --environment development)
deploy-prod - Deploy to production with verbose output (deploy
              --environment production --verbose)
```

Nothing validates aliases automatically. Call `CommandAttributeUtility.GetCommandNameProblems()` from a unit test to catch duplicate command names, aliases that collide with a command name or with a reserved keyword, aliases claimed by two commands, and empty aliases:

```csharp
[Fact]
public void NoCommandNameProblems()
{
    var util = new CommandAttributeUtility(new DefaultProgramOptions());

    Assert.Empty(util.GetCommandNameProblems(typeof(MyCommand).Assembly));
}
```

## Reusing Command Logic

A command can run another command in process rather than shelling out to the command line. Use `ExecuteCommandAsync<T>()`, which returns the command instance so you can read results back off it.

Expose whatever the caller needs as public properties set in `OnExecute()`:

```csharp
[Command(Name = "greeting", Description = "Builds a greeting for a person")]
public class GreetingCommand : Command
{
    public GreetingCommand(CommandExecutionInfo info, ITextOutputProvider outputProvider)
        : base(info, outputProvider) { }

    public string Greeting { get; private set; } = string.Empty;

    public override ArgumentCollection GetArguments()
    {
        var args = new ArgumentCollection();
        args.AddString("name").AsRequired().WithDescription("Name of the person to greet");
        return args;
    }

    protected override Task OnExecute(CancellationToken cancellationToken)
    {
        Greeting = $"Hello, {Arguments.GetStringValue("name")}!";
        WriteLine(Greeting);

        return Task.CompletedTask;
    }
}
```

```csharp
[Command(Name = "greet-everybody", Description = "Greets several people")]
public class GreetEverybodyCommand : Command
{
    public GreetEverybodyCommand(CommandExecutionInfo info, ITextOutputProvider outputProvider)
        : base(info, outputProvider) { }

    public override ArgumentCollection GetArguments()
    {
        var args = new ArgumentCollection();
        args.AddString("names").AsRequired().WithDescription("Comma separated list of names");
        return args;
    }

    protected override async Task OnExecute(CancellationToken cancellationToken)
    {
        var names = Arguments.GetStringValue("names")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        foreach (var name in names)
        {
            var command = await ExecuteCommandAsync<GreetingCommand>(
                args => args["name"] = name, cancellationToken: cancellationToken);

            WriteLine(command.Greeting);
        }
    }
}
```

Things worth knowing:

- The command that gets run shares the calling command's program options, configuration, and output provider.
- It runs in **quiet mode** by default, which suppresses its `WriteLine()` output so it does not write over the calling command's output. Pass `quiet: false` to let it write.
- A validation failure **throws** a `KnownException` instead of printing usage information. Running a command from the command line prints usage and returns, which would leave the calling command with no way of knowing that the command never ran.
- The process exit code is left alone — nothing below the console entry point touches it. A command reports how it went by returning a `CommandResult`.
- `CreateCommand<T>()` builds the command without running it, if you need to inspect or configure it first.
- Commands nested more than `CommandFrameworkConstants.MaxCommandNestingDepth` levels deep throw, so an accidental "A calls B calls A" loop produces a clear error rather than a stack overflow.

## Configuration

There are two separate kinds of configuration, and the **[Configuration Reference](https://github.com/benday-inc/Benday.CommandsFramework/blob/main/CONFIGURATION.md)** covers
both in detail.

### Stored Configuration

Use `FromConfig()` for a value the *user* of your tool sets once, such as an API key, instead of
typing it every time:

```csharp
args.AddString("api-key")
    .FromConfig()
    .AsRequired()
    .WithDescription("Your API key");
```

```bash
mytool set-configuration --name api-key --value abc123
mytool api-call                          # uses the stored value
mytool api-call --api-key other          # the command line wins
```

A stored value beats a default from `WithDefaultValue()`. When a required value is missing, the
message gives the exact `set-configuration` command to run. `mytool check-configuration` lists
every value the tool reads and whether it is set.

Values are stored as plain text in the user's home directory. See
[Where Values Are Stored](https://github.com/benday-inc/Benday.CommandsFramework/blob/main/CONFIGURATION.md#where-values-are-stored).

### Application Settings

Use application settings for values that you supply as the tool's *author*, through
`appsettings.json`, environment variables or any other .NET configuration source:

```csharp
CommandsApp
    .Create<MyCommand>(args)
    .WithAppSettings()                                         // appsettings.json + environment variables
    .WithConfigFile("appsettings.local.json", optional: true)  // another JSON file
    .Run();
```

Commands read these by taking `IConfiguration` as a constructor parameter. `FromConfig()` does
**not** read them. See [Application Settings](https://github.com/benday-inc/Benday.CommandsFramework/blob/main/CONFIGURATION.md#application-settings).

## Dependency Injection

Register services with `ConfigureServices()` and use them in commands that inherit from `DependencyInjectionCommand`:

```csharp
// Program.cs
CommandsApp
    .Create<GreetCommand>(args)
    .WithAppInfo("My Tool", "https://www.example.com")
    .ConfigureServices(services =>
    {
        services.AddSingleton<IGreetingService, GreetingService>();
    })
    .Run();

// Or with access to configuration:
CommandsApp
    .Create<GreetCommand>(args)
    .WithAppSettings()
    .ConfigureServices((services, config) =>
    {
        services.Configure<MyOptions>(config.GetSection("MyOptions"));
        services.AddSingleton<IGreetingService, GreetingService>();
    })
    .Run();
```

```csharp
// Command using DI
[Command(Name = "greet", Description = "Greet with DI", IsAsync = true)]
public class GreetCommand : DependencyInjectionCommand
{
    public GreetCommand(CommandExecutionInfo info, ITextOutputProvider outputProvider)
        : base(info, outputProvider) { }

    public override ArgumentCollection GetArguments()
    {
        var args = new ArgumentCollection();
        args.AddString("name").AsRequired().WithDescription("Name to greet");
        return args;
    }

    protected override Task OnExecute()
    {
        var service = GetRequiredService<IGreetingService>();
        WriteLine(service.GetGreeting(Arguments.GetStringValue("name")));
        return Task.CompletedTask;
    }
}
```

## Async Commands

For commands that need async operations, inherit from `AsynchronousCommand`:

```csharp
[Command(Name = "fetch", Description = "Fetch data from API", IsAsync = true)]
public class FetchCommand : AsynchronousCommand
{
    public FetchCommand(CommandExecutionInfo info, ITextOutputProvider outputProvider)
        : base(info, outputProvider) { }

    public override ArgumentCollection GetArguments()
    {
        var args = new ArgumentCollection();
        args.AddString("url").AsRequired().WithDescription("URL to fetch");
        return args;
    }

    protected override async Task OnExecute()
    {
        var url = Arguments.GetStringValue("url");
        // async work here
        await Task.CompletedTask;
    }
}
```

## CommandsApp Builder Reference

| Method | Description |
|--------|-------------|
| `RunAsync(args)` | **Static.** Create, configure from assembly metadata, and run in one call |
| `RunAsync<TCommand>(args)` | **Static.** Same, with commands discovered in the assembly containing `TCommand` |
| `Create<TCommand>(args)` | Create builder, discover commands from the assembly containing `TCommand` |
| `Create(args)` | Create builder, discover commands from the entry assembly |
| `Create(args, assembly)` | Create builder with explicit assembly |
| `WithAppInfoFromAssembly()` | Fill in name, version and website from assembly metadata, leaving anything already set alone |
| `WithAppInfo(name, website)` | Set application name and website |
| `WithAppInfo(name, version, website)` | Set application name, version, and website |
| `WithVersion(version)` | Set version string |
| `WithVersionFromAssembly()` | Auto-detect version from assembly file version |
| `WithAppSettings(optional)` | Load `appsettings.json` and environment variables |
| `WithConfigFile(filename, optional)` | Load an additional JSON config file |
| `WithEnvironmentVariables()` | Add environment variables to configuration |
| `ConfigureConfiguration(action)` | Direct access to `IConfigurationBuilder` for custom sources |
| `ConfigureServices(action)` | Register services for dependency injection |
| `ConfigureServices(action<services, config>)` | Register services with access to `IConfiguration` |
| `ConfigureOptions(action)` | Configure `DefaultProgramOptions` directly |
| `ConfigureUsageDisplay(action)` | Configure how usage/help is displayed |
| `UsesConfiguration(bool)` | Enable/disable built-in configuration storage |
| `Run()` | Build and run the application, returning the exit code |
| `RunAsync(cancellationToken)` | Build and run the application asynchronously, returning the exit code |

## Multi-level Commands

Give a command a `Group` and it is run as two words:

```csharp
[Command(Group = "widget", Name = "list", Description = "Lists the widgets")]
public class WidgetListCommand : Command
```

```bash
mytool widget list --filter blue
```

Resolution is greedy longest-first, so a two-word name wins over a one-word name that happens
to match the first word. A group on its own is not a command.

A command name that matches nothing is reported with what was probably meant:

```
$ mytool greting --name Ann
Invalid command name 'greting'. Did you mean 'greeting'?

$ mytool widget
Invalid command name 'widget'. Did you mean one of these? 'widget list', 'widget show'
```

It recognises a group typed on its own, a name with a typo in it, and the right words typed
incompletely or in the wrong order (`list widget`, or `workitem` for `getworkitem`). Nothing is
run on a guess — it is still an error, on stderr, with a failing exit code — and when nothing is
close it says nothing extra. `CommandRegistry.GetSuggestions()` is the same lookup for a program
that reports its own errors.

`Group` is deliberately separate from `Category`. Category is a display heading for the command
list — strings like "Work Items" — and using it as a prefix would produce command names nobody
would type. Grouping is a rename, not a prefix.

Adopting groups in an existing tool does not have to break anyone's scripts. Keep the old flat
name as an alias:

```csharp
[Command(Group = "widget", Name = "show",
    Description = "Shows one widget",
    Aliases = ["showwidget"])]
```

Both `mytool widget show --name sprocket` and `mytool showwidget --name sprocket` work, and the
command list shows `widget show (showwidget)`.

## Output Channels

Commands write on three channels, the same split every other command line tool uses:

| Method | What it is for | Console destination |
|--------|----------------|---------------------|
| `WriteLine()` / `Write()` | The result — what the command was asked to produce | stdout |
| `WriteStatus()` | Commentary about the work — progress, notes | stderr |
| `WriteError()` | Failures. Never suppressed by quiet mode | stderr |

This is what makes a command's output pipeable. A command that writes its result with
`WriteLine()` and everything else with `WriteStatus()` can have its output redirected to a
file without the commentary landing in it:

```bash
mytool export --format json > data.json     # only the result is captured
```

`StringBuilderTextOutputProvider` captures the channels separately, so a test can assert on
the payload without the chatter:

```csharp
Assert.Equal(expectedJson, output.GetResultOutput());
Assert.Contains("Exported 42 rows", output.GetStatusOutput());
```

`GetOutput()` still returns everything in the order it was written.

If you have written your own `ITextOutputProvider`, nothing breaks — `WriteStatus()` and
`WriteError()` fall back to `WriteLine()` until you override them.

## Reporting Progress

```csharp
protected override async Task OnExecute(CancellationToken cancellationToken)
{
    var items = await LoadItems(cancellationToken);

    for (var i = 0; i < items.Count; i++)
    {
        cancellationToken.ThrowIfCancellationRequested();

        ReportProgress($"Processing {items[i].Name}", i + 1, items.Count);
    }

    WriteLine($"Processed {items.Count} items.");
}
```

Progress goes to the diagnostic channel, so it never lands inside a redirected result:

```bash
mytool process > results.txt     # progress still shows on screen; results.txt has only results
mytool process 2>/dev/null       # progress silenced, results still produced
```

On a terminal the console provider redraws a single line in place. When stderr is redirected it
writes plain lines instead — otherwise the carriage returns would fill the destination with
unreadable spam. `CommandBase.Progress` is an `IProgress<CommandProgress>`, so it can be handed
straight to any API that already takes one.

In a test, assert on what was reported:

```csharp
Assert.Equal(3, output.ProgressReports.Count);
Assert.Equal(1.0, output.ProgressReports[^1].Fraction);
```

## Prompting for Input

Commands read input through `ITextInputProvider`, the counterpart to `ITextOutputProvider`.
`CommandBase` gives you `ReadLine()`, `Prompt()` and `PromptForYesNo()`:

```csharp
protected override void OnExecute()
{
    var name = Arguments.GetStringValue("name");

    if (string.IsNullOrWhiteSpace(name))
    {
        name = Prompt("What is your name? ");
    }

    if (PromptForYesNo($"Say hello to {name}?"))
    {
        WriteLine($"Hello, {name}!");
    }
}
```

Because the provider comes from the program options rather than from the console, an
interactive command is testable — queue up the answers and run it:

```csharp
var output = new StringBuilderTextOutputProvider();
var input = new QueuedTextInputProvider("Ben", "y");

var options = new DefaultProgramOptions
{
    ApplicationName = "My CLI Tool",
    OutputProvider = output,
    InputProvider = input
};

// ...run the command, then assert
Assert.Contains("Hello, Ben!", output.GetOutput());
Assert.Equal(2, input.ReadCount);
```

| Type | Description |
|------|-------------|
| `ConsoleTextInputProvider` | Reads from the console. The default. |
| `QueuedTextInputProvider` | Hands out queued lines, then `null`. For tests. |

## Shell Completion

Any tool can print a completion stub for `pwsh`, `zsh` or `bash`:

```bash
mytool completion --shell pwsh >> $PROFILE
mytool completion --shell zsh  >> ~/.zshrc
mytool completion --shell bash >> ~/.bashrc
```

The stub is a fixed few lines that hand the whole command line back to the tool through a
hidden `--complete` keyword and turn the answer into whatever the shell wants. Nothing about
the tool's commands is baked into it, so it never goes stale — add a command or an argument and
completion knows about it with nothing to regenerate.

That is affordable because answering is cheap. Completing a command name reads the registry and
instantiates nothing; only once a command name resolves does the framework create **that one
command** to ask it for its arguments.

Command names come with their descriptions:

```
$ mytool <TAB>
greet-everybody   Reuses the greeting command to greet several people
greeting          Builds a greeting for a person
```

then that command's argument names, the framework's own reserved arguments included, and then a
`WithAllowedValues()` list when the argument has one:

```
$ mytool deploy --environment <TAB>
production  development  staging
```

For a file or directory argument the tool answers with a **directive** — `:file:PATTERN` or
`:dir` — instead of a list of paths, and the shell completes the path itself, because it
already knows how to and it quotes what it finds correctly. An argument that also declares
`DiscoverSingleMatch("*.json")` narrows its directive to that pattern, so the shell only offers
the files the command could actually use.

How much of this you see depends on the shell. PowerShell gets the most: descriptions become
tooltips in the completion menu and the directives map onto real provider paths. zsh shows
descriptions and hands paths to `_files`. bash cannot show descriptions at all, so its stub
drops them and offers values only.

## Terminal UI

`tui` opens a terminal interface for the tool: browse its commands, fill one in, and run it
without leaving the terminal. Unlike `gui`, which shells out to the separately installed
`cmdui`, this runs inside the tool's own process — which is why it is a compile-time
reference rather than something a user can install afterwards.

Add the package and one line:

```bash
dotnet add package Benday.CommandsFramework.Tui
```

```csharp
using Benday.CommandsFramework;
using Benday.CommandsFramework.Tui;

return await CommandsApp
    .Create<MyCommand>(args)
    .WithAppInfoFromAssembly()
    .WithTui()
    .RunAsync();
```

```bash
mytool tui
```

`.WithTui()` is an extension on the `CommandsApp` builder. A program that configures
`DefaultProgramOptions` and runs `DefaultProgram` directly sets the same thing itself:

```csharp
var options = new DefaultProgramOptions();

options.ApplicationName = "My CLI Tool";
options.TuiHost = new SpectreTuiHost();

var program = new DefaultProgram(options, assembly);

return await program.RunAsync(args);
```

`tui` is reserved whether or not the tool was built with one, so a command cannot quietly
claim the name. A tool that has not called `.WithTui()` says what its author has to add
rather than offering to install anything — no runtime install can supply a compile-time
reference.

What the interface does:

- **Browse** the commands, grouped by `Category` and nested by `Group`, with a fuzzy filter
  across names, aliases, categories and descriptions. A `[CommandAlias]` that supplies
  argument values gets its own section and opens a form already filled in with them. Opening
  the browser instantiates no commands, so it costs about what shell completion costs rather
  than what `--json` costs.
- **Fill in** a form whose widget for each field comes from the argument itself: a list of
  choices for `WithAllowedValues()`, a toggle for a boolean, a path field for a file or
  directory argument. `WithFriendlyName()` becomes the field label. A value the argument
  refuses is never stored, and what is wrong with the form as a whole is reported by the
  command's own validation — so a missing `FromConfig()` value still names the
  `set-configuration` call that would supply it.
- **Copy the command line** the form adds up to, rendered in whichever syntax the tool
  accepts. The interface teaches the command line: you find a command in a form and graduate
  to typing it.
- **Run it** in process and watch the output arrive, with the result, status and error
  channels kept visually apart and progress redrawn in place. A command that prompts is asked
  through the interface, so `Prompt()` and `PromptForYesNo()` work with no knowledge that
  they are inside one. Ctrl-C cancels the command rather than the interface.
- **Look through the rows** a command wrote with [`WriteTable()`](#commandtable). After the
  run, enter opens the table full screen: arrow keys to move, `s` to sort by the next column
  (numbers and dates sort as what they are), `/` to filter to rows containing every word
  typed, enter for every column of one row including the hidden ones, `c` to copy what
  identifies the row, and `o` to open a column marked `AsLink()` in the browser. `?` lists
  the keys. A command that still writes its table with `WriteLine()` runs as it always did;
  it just has no rows to look through.
- **Run a command on a row.** Where the command that wrote the table declares
  [row actions](#row-actions), enter runs the first one on the selected row, `a` lists all of
  them, and `e` stops at the command's form first. The row fills in the arguments. A command
  that needs something the row does not have opens its form with the rest filled in. If the
  command it runs writes a table too, that table opens, and esc comes back to the first one
  exactly as it was left. `r` runs the listing command again, keeping the filter, the sort
  and the selected row. `d` shows every column of the row, which is what enter does on a
  table with no actions.

Running in process is what makes this different from `cmdui`: the form holds the real
`IArgument` objects rather than a JSON mirror of them, so validating a field is a direct call
and a file argument's `MustExist` is checked against the machine the tool actually runs on —
which is not something a file picker in a browser can do.

The package targets `net10.0`, `net11.0` and `netstandard2.1`, the same as the framework itself.

## Data Formatting Utilities

The framework includes utility classes in `Benday.CommandsFramework.DataFormatting` for working with tabular and CSV data inside your commands.

### TableFormatter

Format data as aligned, column-padded tables for console output. Supports optional row filtering.

```csharp
using Benday.CommandsFramework.DataFormatting;

var formatter = new TableFormatter();

formatter.AddColumn("Name");
formatter.AddColumn("Role");
formatter.AddColumn("Location");

formatter.AddData("Alice", "Developer", "Seattle");
formatter.AddData("Bob", "Designer", "Portland");
formatter.AddData("Carol", "Manager", "Denver");

WriteLine(formatter.FormatTable());
```

Output:
```
Name  Role      Location
Alice Developer Seattle
Bob   Designer  Portland
Carol Manager   Denver
```

Use `AddDataWithFilter()` to only include rows where any column value contains a search string (case-insensitive):

```csharp
formatter.AddDataWithFilter("port", "Bob", "Designer", "Portland");   // included
formatter.AddDataWithFilter("port", "Alice", "Developer", "Seattle"); // excluded
```

### CommandTable

`WriteLine(formatter.FormatTable())` hands over text. `WriteTable()` hands over the rows, and on a console prints the same thing. The difference is for anything that can do more with rows than print them — a test asserting on what a command produced, or an interface that sorts and filters.

```csharp
using Benday.CommandsFramework.DataFormatting;

var table = new CommandTable("Work items");

table.AddColumn("Id").AsKey().AlignRight();
table.AddColumn("Title");
table.AddColumn("Changed").WithFormat("yyyy-MM-dd");
table.AddColumn("Url").AsLink().Hidden();

table.AddRow(item.Id, item.Title, item.ChangedDate, item.WebUrl);

WriteTable(table);
```

Or from a list of objects, one row each:

```csharp
WriteTable(CommandTable.From(repos, "Repositories")
    .Column("Name", x => x.Name)
    .Column("Id", x => x.Id).AsKey()
    .Column("Url", x => x.WebUrl).AsLink());
```

- **Cells are values, not text.** A column formats its value for display (`WithFormat()`), and the value itself is kept, so a date or a number can be sorted as what it is.
- **A column has a key as well as a heading.** The key defaults to the heading with the whitespace removed (`"Ref Name"` → `RefName`), is matched without regard to case, and can be set with `AddColumn(name, key)`. Refer to a column by its key and rewording the heading breaks nothing.
- **`Hidden()` columns travel with the row but are not printed** — an id or an address that would waste the width of a list.
- **A command that already builds a `TableFormatter` changes one line:** `WriteLine(formatter.FormatTable())` becomes `WriteTable(formatter)`, and prints exactly what it printed before.
- A table is result output: it goes to stdout and quiet mode suppresses it.

In a test, `StringBuilderTextOutputProvider.Tables` holds every table that was written:

```csharp
var table = Assert.Single(output.Tables);

Assert.Equal(3, table.Rows.Count);
Assert.Equal("Grommet", table.Rows[2].GetText("Name"));
```

### Row actions

A command that lists things and a command that does something to one of them are usually both there already. `[RowAction]` joins them: it says a row of the table this command writes can be handed to that command.

```csharp
[Command(Name = "listworkitems")]
[RowAction("Show", Command = "getworkitem", Arguments = ["id={Id}"])]
[RowAction("Close", Command = "setworkitemstate",
    Arguments = ["id={Id}", "state=Closed"], When = "State!=Closed")]
public class ListWorkItemsCommand : Command
```

Nothing on a console changes. In the [terminal UI](#terminal-ui), enter on a row runs `getworkitem` for it.

- **Arguments are written as they are on a `[CommandAlias]`**: `name=value`, or a bare name for a flag. `{Key}` is replaced with the text of the column that has that key, for the selected row.
- **The first action is what enter does.** The rest are a key away.
- **`When`** offers an action only on some rows: `Column=value` or `Column!=value`, compared without regard to case.
- **`Table`** ties an action to one table by name, for a command that writes several. Without it the action applies to every table the command writes.
- **Arguments carry over.** Whatever was typed for the listing command is handed to the next one wherever it has an argument by the same name, so an action does not have to repeat which server and which project. What the action sets wins. Values from stored configuration are not carried; the next command reads them itself.
- **`Command` is the name as typed** — `widget show` for a command in a group — and can be an alias.

Row actions travel in the `--json` schema as each command's `RowActions`, with the command they run already resolved to its real name (`CommandPath`), any `[CommandAlias]` values folded into `Arguments`, and the condition taken apart into `WhenColumn`, `WhenValue` and `WhenIsNegated`.

A mistake in an action is otherwise only found by someone selecting a row and pressing a key, so check from a unit test:

```csharp
Assert.Empty(registry.Problems);                       // a command that does not exist, a duplicate, a bad When
Assert.Empty(utility.GetArgumentProblems(assembly));   // an argument the command does not define
```

A `{Key}` naming a column the table does not have cannot be checked ahead of time, because columns only exist once a table is written. The action is listed as unavailable, with the reason.

### CsvReader

Read and iterate over CSV files or strings. Supports header rows, quoted values with embedded commas and newlines, and column access by name or index.

```csharp
using Benday.CommandsFramework.DataFormatting;

// From a file
var reader = CsvReader.FromFile("/path/to/data.csv");

// Or from a string
var reader = new CsvReader("Name,Age,City\nAlice,30,Seattle\nBob,25,Portland");

foreach (var row in reader)
{
    // Access by column name
    var name = row["Name"];
    var age = row["Age"];

    // Or by index
    var city = row[2];

    Console.WriteLine($"{name} is {age} years old and lives in {city}");
}
```

### CsvWriter

Build CSV data in memory, edit existing CSV content, and write to file or string. Handles quoting of values that contain commas, newlines, or quotes.

```csharp
using Benday.CommandsFramework.DataFormatting;

// Create from scratch
var writer = new CsvWriter();
writer.AddColumns("Name", "Age", "City");
writer.AddRow("Alice", "30", "Seattle");
writer.AddRow("Bob", "25", "Portland");

// Save to file
writer.SaveToFile("/path/to/output.csv");

// Or get as string
var csvString = writer.ToCsvString();
```

Edit existing CSV data by loading from a `CsvReader`:

```csharp
var reader = CsvReader.FromFile("/path/to/data.csv");
var writer = new CsvWriter(reader);

// Modify a value
writer.SetValue(0, "City", "Tacoma");

// Add a new row
writer.AddRow("Carol", "35", "Denver");

// Remove a row
writer.RemoveRow(1);

writer.SaveToFile("/path/to/updated.csv");
```

## Built-in Keywords

- `--help` — Display usage information for a command
- `--json` — Output the full command schema as JSON (used by tooling)
- `gui` — Launch the CmdUi web interface for this tool
- `tui` — Launch the terminal interface for this tool, when it was built with one (see [Terminal UI](#terminal-ui))
- `completion` — Print the shell completion script (`--shell pwsh|zsh|bash`)
- `--quiet` — Suppress a command's `WriteLine()` output. Applied automatically to commands that are run by another command.
- `--` — End of options. Everything after it is a value, even if it starts with a dash.


