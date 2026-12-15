# Configuration Reference

How a tool built with `Benday.CommandsFramework` stores settings and reads them back. For
installation and everything else, start with the [README](README.md). For the other argument
options, see the [Argument Reference](ARGUMENTS.md).

- [Two Kinds of Configuration](#two-kinds-of-configuration)
- [Stored Configuration in Five Minutes](#stored-configuration-in-five-minutes)
- [Where a Value Comes From](#where-a-value-comes-from)
- [FromConfig() in Detail](#fromconfig-in-detail)
- [The Configuration Commands](#the-configuration-commands)
- [Where Values Are Stored](#where-values-are-stored)
- [Turning the Configuration Commands Off](#turning-the-configuration-commands-off)
- [Reading Stored Values in Code](#reading-stored-values-in-code)
- [Testing Commands That Use FromConfig()](#testing-commands-that-use-fromconfig)
- [Application Settings](#application-settings)

## Two Kinds of Configuration

The framework has two separate configuration systems. They do not read each other's values.

| | Stored configuration | Application settings |
|---|---|---|
| Holds | Values each *user* of the tool sets once, such as an API key or a server URL | Values the tool's *author* supplies, such as `appsettings.json` and environment variables |
| Set with | `mytool set-configuration` | Files and environment variables |
| Read with | `FromConfig()` on an argument | `IConfiguration` through dependency injection |
| Turned on by | On by default | `WithAppSettings()` and related methods |

**`FromConfig()` reads stored configuration only.** It does not see `appsettings.json` or
environment variables.

## Stored Configuration in Five Minutes

Mark the arguments that should be remembered:

```csharp
public override ArgumentCollection GetArguments()
{
    var args = new ArgumentCollection();

    args.AddString("api-key")
        .FromConfig()
        .AsRequired()
        .WithDescription("Your API key");

    args.AddString("base-url")
        .FromConfig()
        .AsNotRequired()
        .WithDefaultValue("https://api.example.com")
        .WithDescription("API base URL");

    return args;
}
```

Read them like any other argument. The command does not need to know where the value came from:

```csharp
protected override Task OnExecute(CancellationToken cancellationToken)
{
    var apiKey = Arguments.GetStringValue("api-key");
    var baseUrl = Arguments.GetStringValue("base-url");

    // ...
    return Task.CompletedTask;
}
```

The user stores each value once:

```bash
mytool set-configuration --name api-key --value abc123
mytool api-call                          # uses abc123
mytool api-call --api-key other          # uses other, this time only
```

## Where a Value Comes From

For an argument marked `FromConfig()`, the first of these that has a value wins:

1. The command line
2. Values preset by a [command alias](README.md#aliases-that-supply-argument-values)
3. Stored configuration
4. The default from `WithDefaultValue()`

Before v6.0, the default was used even when there was a stored value.

## FromConfig() in Detail

**The stored name is the argument's name.** `AddString("api-key").FromConfig()` reads the value
stored as `api-key`. Every command with a `FromConfig()` argument of that name shares the same
value, so use the same name everywhere you mean the same setting.

**Stored names are case-sensitive**, unlike argument names. A value stored as `Api-Key` is not
found by an argument named `api-key`.

**It works on every argument type.** Values are stored as text and converted when the command
runs. One that cannot be converted fails validation, unless the command line supplies a usable
value:

```
retries: 'abc' is not valid. Expected a whole number.
```

**A missing required value says how to fix it:**

```
** INVALID ARGUMENT **
api-key is required. Supply it with --api-key value, or store it once with: set-configuration --name api-key --value value
```

This happens during validation, before the command starts any work.

**Usage output lists these arguments separately:**

```
** CONFIGURATION **
(set via 'set-configuration', can override via command line)
--api-key <String>         - Your API key
[--base-url <String>]      - API base URL
                             (default: https://api.example.com)
```

## The Configuration Commands

Every tool gets these unless it [turns them off](#turning-the-configuration-commands-off):

| Command | What it does |
|---|---|
| `set-configuration --name api-key --value abc123` | Stores a value, replacing any existing one |
| `get-configuration` | Prints every stored value |
| `get-configuration --name api-key` | Prints one stored value |
| `remove-configuration --name api-key` | Deletes a stored value |
| `check-configuration` | Lists every value the tool reads and whether it is set |
| `check-configuration --missingonly` | Lists only the ones that are not set |

`set-configuration` accepts any name and does not check that a command uses it. If a value seems
to be ignored, run `check-configuration` to see the names the tool really reads:

```
$ mytool check-configuration
api-key - NOT SET (required)
    used by: api-call, api-upload
    set it with: set-configuration --name api-key --value value
base-url - set (optional)
    used by: api-call, api-upload
```

It builds that list from the `FromConfig()` arguments on your commands, so there is nothing extra
to maintain. It reports only what is stored: an argument with a default still shows as `NOT SET`.

## Where Values Are Stored

Values go in a JSON file under the user's home directory:

```
~/{ConfigurationFolderName}/config.json
```

The folder name is the application name unless you choose one. Choosing one is a good idea,
because renaming the application later would otherwise lose everyone's settings:

```csharp
await CommandsApp
    .Create<MyCommand>(args)
    .WithAppInfo("My Tool", "https://www.example.com")
    .ConfigureOptions(options => options.ConfigurationFolderName = ".mytool")
    .RunAsync();
```

**Values are stored as plain text, and `get-configuration` prints them in full.** Anyone who can
read the user's files can read them. Passwords and long-lived secrets belong in a secret store
instead.

## Turning the Configuration Commands Off

```csharp
CommandsApp
    .Create<MyCommand>(args)
    .UsesConfiguration(false)
```

This removes the four commands from the tool. It does not stop `FromConfig()` arguments from
reading a file that already exists, so remove `FromConfig()` too if the tool should not use stored
values at all. The tool still needs an application name.

## Reading Stored Values in Code

Prefer `FromConfig()`: it gives you validation, usage output and `check-configuration` with no
extra code. For the cases it does not fit, such as a name that is only known at run time, use
`ExecutionInfo.Configuration`:

```csharp
if (ExecutionInfo.Configuration.HasValue("last-project"))
{
    var project = ExecutionInfo.Configuration.GetValue("last-project");
}

ExecutionInfo.Configuration.SetValue("last-project", "Widgets");
```

`GetValue()` returns an empty string when there is no such value.
`ExecutionInfo.GetRequiredConfigurationValue("name")` throws a `KnownException` instead. Values
read this way do not appear in `check-configuration`.

## Testing Commands That Use FromConfig()

`ExecutionInfo.Configuration` is an `ICommandConfigurationManager`, so a test can supply its own
and leave the real file alone. This one keeps values in memory:

```csharp
public class InMemoryConfigurationManager : ICommandConfigurationManager
{
    private readonly Dictionary<string, string> _values = new();

    public bool ConfigFileExists() => true;
    public bool HasValue(string key) => _values.ContainsKey(key);
    public string GetValue(string key) => _values.GetValueOrDefault(key, string.Empty);
    public IDictionary<string, string> GetValues() => _values;
    public void SetValue(string key, string val) => _values[key] = val;
    public void RemoveValue(string key) => _values.Remove(key);
}
```

```csharp
var executionInfo = new ArgumentCollectionFactory().Parse(["api-call"]);

executionInfo.Configuration = new InMemoryConfigurationManager();
executionInfo.Configuration.SetValue("api-key", "test-key");

var output = new StringBuilderTextOutputProvider();
var command = new ApiCallCommand(executionInfo, output);

var result = await command.ExecuteAsync();
```

## Application Settings

Application settings are standard .NET configuration. Turn them on in `Program.cs`:

```csharp
await CommandsApp
    .Create<MyCommand>(args)
    .WithAppInfo("My Tool", "https://www.example.com")
    .WithAppSettings()                                         // appsettings.json + environment variables
    .WithConfigFile("appsettings.local.json", optional: true)  // another JSON file
    .RunAsync();
```

Call `WithAppSettings()` first: it starts a new configuration and discards any sources added
before it. The files are read from the directory the tool is installed in, not the directory the
user runs it from. Later sources override earlier ones.

| Method | Adds |
|---|---|
| `WithAppSettings()` | `appsettings.json` and environment variables. Pass `optional: true` if the file may be missing |
| `WithConfigFile(filename, optional)` | Another JSON file |
| `WithEnvironmentVariables()` | Environment variables, if you are not using `WithAppSettings()` or need them to override a later file |
| `ConfigureConfiguration(action)` | Any other source |

`ConfigureConfiguration()` gives you the `IConfigurationBuilder`:

```csharp
.ConfigureConfiguration(config =>
{
    config.AddInMemoryCollection(new[]
    {
        new KeyValuePair<string, string?>("MySection:MyKey", "MyValue")
    });
})
```

`IConfiguration` is registered for dependency injection, so a command can ask for it:

```csharp
[Command(Name = "show-setting", Description = "Shows a setting")]
public class ShowSettingCommand : Command
{
    private readonly IConfiguration _configuration;

    public ShowSettingCommand(
        CommandExecutionInfo info, ITextOutputProvider output, IConfiguration configuration)
        : base(info, output)
    {
        _configuration = configuration;
    }

    public override ArgumentCollection GetArguments() => new();

    protected override Task OnExecute(CancellationToken cancellationToken)
    {
        WriteLine(_configuration["MySection:MyKey"] ?? "(not set)");
        return Task.CompletedTask;
    }
}
```

To use settings while registering services, use the `ConfigureServices()` overload that takes both:

```csharp
.ConfigureServices((services, configuration) =>
{
    services.AddSingleton(new ApiClient(configuration["Api:BaseUrl"]!));
})
```
