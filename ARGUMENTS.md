# Argument Reference

Every option for defining a command's arguments with `Benday.CommandsFramework`. For installation,
a first command and everything else, start with the [README](README.md).

- [Which Options Work on Which Types](#which-options-work-on-which-types)
- [Call Order](#call-order)
- [Where a Value Comes From](#where-a-value-comes-from)
- [Argument Types](#argument-types)
- [Required and Optional](#required-and-optional)
- [Flags and Empty Values](#flags-and-empty-values)
- [Allowed Values](#allowed-values)
- [Default Values](#default-values)
- [Descriptions and Friendly Names](#descriptions-and-friendly-names)
- [Argument Aliases](#argument-aliases)
- [Positional Arguments](#positional-arguments)
- [File and Directory Existence](#file-and-directory-existence)
- [Finding a Value Instead of Asking for It](#finding-a-value-instead-of-asking-for-it)
- [Config-Backed Arguments](#config-backed-arguments)
- [Argument Rules](#argument-rules)

## Which Options Work on Which Types

| Method | String | Int32 | Boolean | DateTime | File | Directory |
|---|---|---|---|---|---|---|
| `AsRequired()` / `AsNotRequired()` | yes | yes | yes | yes | yes | yes |
| `WithDescription()` | yes | yes | yes | yes | yes | yes |
| `WithFriendlyName()` | yes | yes | yes | yes | yes | yes |
| `WithAlias()` | yes | yes | yes | yes | yes | yes |
| `WithDefaultValue()` | yes | yes | yes | yes | yes | yes |
| `FromPositionalArgument()` | yes | yes | yes | yes | yes | yes |
| `FromConfig()` | yes | yes | yes | yes | yes | yes |
| `AllowEmptyValue()` | yes | no effect | yes | no effect | yes | yes |
| `WithAllowedValues()` | yes | does not compile | does not compile | does not compile | yes | yes |
| `MustExist()` / `ExistenceOptional()` | throws | throws | throws | throws | yes | yes |
| `DiscoverSingleMatch()` | throws | throws | throws | throws | yes | yes |

"Throws" means an `InvalidOperationException` when the argument is defined.

## Call Order

The methods can be chained in any order, with one exception: `WithAllowedValues()` has to come
first, right after `AddString()`, `AddFile()` or `AddDirectory()`. It is defined on
`StringArgument`, and the other methods return the more general `Argument<T>`.

```csharp
args.AddString("format").WithAllowedValues("json", "xml").AsRequired();   // compiles
args.AddString("format").AsRequired().WithAllowedValues("json", "xml");   // does not
```

## Where a Value Comes From

The first of these that supplies a value wins:

1. The command line
2. Values preset by a [command alias](README.md#aliases-that-supply-argument-values)
3. Stored configuration, for arguments marked `FromConfig()`
4. The default from `WithDefaultValue()`
5. A search, for arguments marked `DiscoverSingleMatch()`

## Argument Types

| Method | Reads as | Read it with |
|---|---|---|
| `AddString("name")` | text | `Arguments.GetStringValue("name")` |
| `AddInt32("count")` | whole number | `Arguments.GetInt32Value("count")` |
| `AddBoolean("verbose")` | `true` or `false` | `Arguments.GetBooleanValue("verbose")` |
| `AddDateTime("start-date")` | date and time | `Arguments.GetDateTimeValue("start-date")` |
| `AddFile("input")` | path to a file | `Arguments.GetPathToFile("input")` |
| `AddDirectory("output-dir")` | path to a directory | `Arguments.GetPathToDirectory("output-dir")` |

`Arguments.HasValue("name")` says whether there is a value at all. Without one, the `Get` methods
for strings, numbers, booleans and dates return `""`, `0`, `false` and `DateTime.MinValue`.

A value that cannot be converted fails validation, even when the argument is optional or has a
default:

```
count: 'abc' is not valid. Expected a whole number.
```

## Required and Optional

Arguments are **required unless you say otherwise**. `AsRequired()` states it explicitly and
`AsNotRequired()` turns it off. Usage output puts optional arguments in square brackets:

```
--environment <String> - Target environment
[--mode <String>]      - Optional run mode
```

A required argument with a default value is satisfied by the default.

## Flags and Empty Values

`AllowEmptyValue()` means something different for each type that uses it:

- **Boolean:** makes the argument a flag, so `--verbose` on its own means `true`. Without it, a
  value has to be given: `--verbose true`.
- **String, file and directory:** lets a required argument be empty.

```csharp
args.AddBoolean("verbose").AsNotRequired().AllowEmptyValue()
    .WithDescription("Show more detail");
```

## Allowed Values

`WithAllowedValues()` restricts an argument to a fixed list. Anything else fails validation and
the command does not run:

```csharp
args.AddString("environment")
    .WithAllowedValues("dev", "staging", "prod")
    .AsRequired()
    .WithDescription("Target environment");
```

The list is printed in the usage output, and again when the value is wrong:

```
--environment <String> - Target environment
                         (allowed: dev, staging, prod)

** INVALID ARGUMENT **
environment: 'bogus' is not valid. Allowed values: dev, staging, prod
```

- **Call it first.** See [Call Order](#call-order).
- **Matching ignores case, but the value is passed through as typed.** `--environment PROD` is
  valid and your command reads `PROD`, so compare with `StringComparison.OrdinalIgnoreCase`.
- **An optional argument is only checked when it has a value.** Leaving it off is still valid.
- **Only string, file and directory arguments support it.** Setting the `AllowedValues` property
  on any other type throws an `InvalidOperationException`.

Shell completion offers the list, and the terminal UI and
[cmdui](https://www.nuget.org/packages/Benday.CommandsFramework.CmdUi/) show it as a set of choices.

## Default Values

`WithDefaultValue()` sets the value an argument falls back to when nothing is supplied. It takes
the argument's own type, so an integer argument takes an integer:

```csharp
args.AddString("thing").AsNotRequired()
    .WithDescription("thing to deploy")
    .WithDefaultValue("the-usual-thing");

args.AddInt32("retries").AsNotRequired().WithDefaultValue(3);
```

The default is printed in the usage output:

```
[--thing <String>]     - thing to deploy
                         (default: the-usual-thing)
```

It always shows the configured default, even after a validation failure, rather than whatever was
typed. It is available as `IArgument.DefaultValue` and `IArgument.HasDefaultValue`, and is
included in the `--json` schema.

## Descriptions and Friendly Names

`WithDescription()` is the text shown in the usage output. `WithFriendlyName()` is a human
readable label. It does not change the usage output; it is carried in the `--json` schema and
used as the field label in [cmdui](https://www.nuget.org/packages/Benday.CommandsFramework.CmdUi/):

```csharp
args.AddString("api-key").AsRequired()
    .WithFriendlyName("API Key")
    .WithDescription("Your API key");
```

## Argument Aliases

`WithAlias()` gives an argument a second name, which is handy for a short form:

```csharp
args.AddString("environment").AsRequired()
    .WithAlias("e")
    .WithDescription("Target environment");
```

```bash
mytool deploy --environment production
mytool deploy -e production               # same thing
```

The real argument names are matched first, so an alias can never shadow another argument's name.

**Do not combine `WithAlias()` with `FromPositionalArgument()`.** An argument has one alias, and
`FromPositionalArgument(n)` works by setting it to `POSITION_n`, so whichever is called second
overwrites the first.

These are second names for an *argument*. For a second name for a *command*, see
[Command Aliases](README.md#command-aliases).

## Positional Arguments

`FromPositionalArgument(n)` reads a value from its position instead of making the user type the
name. Positions start at 1 and count the bare values after the command name:

```csharp
args.AddString("source").AsRequired()
    .WithDescription("Source file")
    .FromPositionalArgument(1);

args.AddString("destination").AsNotRequired()
    .WithDescription("Destination file")
    .FromPositionalArgument(2);

args.AddBoolean("overwrite").AsNotRequired().AllowEmptyValue()
    .WithDescription("Overwrite the destination");
```

Named arguments do not use up positions, so they can go anywhere:

```bash
mytool copy input.txt output.txt
mytool copy --overwrite input.txt output.txt   # same source and destination
```

Usage output shows positional arguments in braces:

```
{source:String}         - Source file
[{destination:String}]  - Destination file
```

**Put optional positional arguments last.** Positions count the values actually typed, so leaving
out an optional one in the middle shifts every value after it into the wrong argument, with no
error. `CommandAttributeUtility.GetArgumentProblems(assembly)` finds this mistake. Call it from a
unit test.

**Unix paths:** a value with more than one slash and no colon, like `/home/user/data.txt`, is read
as a value. A value with a single slash, like `/tmp`, is read as an argument name unless the tool
sets `ArgumentSyntax.Posix`. See [Argument Syntax](README.md#argument-syntax).

## File and Directory Existence

`MustExist()` makes validation fail when the file or directory is not there. Existence is not
checked by default, and `ExistenceOptional()` says so explicitly:

```csharp
args.AddFile("input").AsRequired()
    .MustExist()
    .WithDescription("Input file, must already exist");

args.AddDirectory("output-dir").AsNotRequired()
    .ExistenceOptional()
    .WithDescription("Output directory, created if missing");
```

On an optional argument, `MustExist()` is only checked when a value is supplied.

Relative paths are resolved against the current working directory. Read the resolved path with the
argument's `AbsolutePath` property, or with the helpers:

```csharp
var inputPath = Arguments.GetPathToFile("input", mustExist: true, fullyQualifiedPath: true);
var outputPath = Arguments.GetPathToDirectory("output-dir");
```

## Finding a Value Instead of Asking for It

When a path can usually be worked out, `DiscoverSingleMatch()` finds it and only insists when it
cannot:

```csharp
args.AddFile("solution")
    .DiscoverSingleMatch("*.sln")
    .AsRequired()
    .WithDescription("Solution file. Found automatically when there is exactly one here.");
```

| Matches | Required argument | Optional argument |
|---|---|---|
| One | used | used |
| None | fails, and says nothing matched | no value |
| Several | fails, and lists the matches | fails, and lists the matches |

It searches the current directory. Pass `directory` to search somewhere else, and
`recursive: true` to include subdirectories.

The search runs when the command is validated, not when its arguments are defined, so `--json`
does not search the disk for every command in the tool.

## Config-Backed Arguments

`FromConfig()` lets an argument read its value from configuration when it is not on the command
line:

```csharp
args.AddString("api-key")
    .FromConfig()
    .AsRequired()
    .WithDescription("Your API key");
```

When a required one has no value from either place, the message gives the exact
`set-configuration` command to run. These arguments print in their own `** CONFIGURATION **`
section of the usage output. The [Configuration Reference](CONFIGURATION.md) covers storing
values, where they are kept, and testing.

## Argument Rules

Some requirements are about the *combination* of arguments rather than any one of them. Declare
them on the collection and the framework enforces them, prints them in the usage output, and
includes them in the `--json` schema:

```csharp
args.AddString("token").AsNotRequired().WithDescription("Personal access token");
args.AddBoolean("windowsauth").AsNotRequired().AllowEmptyValue();
args.AddString("username").AsNotRequired();
args.AddString("password").AsNotRequired();
args.AddString("mode").WithAllowedValues("simple", "advanced").AsNotRequired();
args.AddInt32("level").AsNotRequired();
args.AddBoolean("simpleflag").AsNotRequired().AllowEmptyValue();

args.ExactlyOneOf("token", "windowsauth");
args.RequiredTogether("username", "password");
args.When("mode", "advanced").Require("level").Forbid("simpleflag");
```

| Rule | Meaning |
|------|---------|
| `ExactlyOneOf(...)` | Exactly one has to be supplied |
| `AtLeastOneOf(...)` | At least one has to be supplied |
| `MutuallyExclusive(...)` | No two of these together; none is required |
| `RequiredTogether(...)` | All of them or none of them |
| `When(arg, value).Require(...)` | Required only when `arg` has that value |
| `When(arg, value).Forbid(...)` | Not allowed when `arg` has that value |

- `When(arg)` with no value means "whenever that argument is supplied at all".
- A boolean set to `false` does not count as supplied.
- Rules are checked only once every individual argument is valid.

Supplying none and supplying several get different messages, because they are different mistakes:

```
$ mytool connect
One of 'token', 'windowsauth' is required.

$ mytool connect --token abc --windowsauth
Only one of 'token', 'windowsauth' can be supplied, but 'token', 'windowsauth' were.
```
