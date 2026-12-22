# Design: structured results and the result viewer

Status: **in progress**. Phases 1 and 2 are implemented; 3 onwards are not.

A way for a command to hand back rows instead of text, and a screen in the TUI that lets a
person sort them, filter them, look at one, and run another command on it. Companion to
`DESIGN-TUI.md`; it starts where that document's phase 3 stops.

## The problem

A command's result is whatever it passed to `WriteLine()`. The TUI shows those lines in
order and that is all it can do, because nothing says that line 7 is work item 1234. So
after a run there is nothing to select, nothing to sort, and no way to get from "the list"
to "this one" without retyping an id into another form.

That gap is what separates a command launcher from something like a work item browser.
Lists, drill-down, row actions, "open in browser" and auto-refresh all need the same thing
first: the rows.

How the two tools produce tabular output today:

| Pattern | Where | Count |
|---|---|---|
| `WriteLine(table.FormatTable())` | slnutil `survey`, `runsql`, `findsolutions`, `generatepipelines`; azdoutil `getworkitemfields` | 5 commands |
| Hand-written `WriteLine($"{a} ({b}): {c}")` loops | most azdoutil list commands | most of them |
| Raw JSON from the server | azdoutil `runworkitemquery` and similar | several |
| Per-command `--csv` / `--json` / `--output` arguments | both tools | scattered |

So the design has to make the first pattern a one-line change, make the second easy to
convert, and not break the fourth.

## Decision: tables go through the output provider

```csharp
public interface ITextOutputProvider
{
    // existing members ...

    void WriteTable(CommandTable table) => WriteLine(table.ToText());
}
```

A default interface member, for the same reason `WriteStatus`, `Width` and `ReportProgress`
are: a provider written before this keeps working and prints the table as text.

On `CommandBase`:

```csharp
protected virtual void WriteTable(CommandTable table)   // result channel; quiet suppresses it
protected void WriteTable(TableFormatter table)         // converts, then calls the above
```

The second overload is the migration path. `WriteLine(table.FormatTable())` becomes
`WriteTable(table)` and the console output is byte-for-byte what it was.

Why not put the table on `CommandResult`:

- `OnExecute()` returns `Task`, not a result. Carrying a table out would mean a new
  property the command sets, which is a second way of producing output with no defined
  order relative to the first.
- A provider call lands **in write order** with everything else. A command that writes a
  heading, a table, and a total keeps that shape in the TUI pane.
- Every existing mechanism already applies: quiet mode, the child-command-runs-quiet rule
  for `ExecuteCommandAsync<T>`, and the `TuiProgramOptions` provider swap.

| Provider | `WriteTable` |
|---|---|
| `ConsoleTextOutputProvider` | not overridden; the default writes `ToText()` to stdout |
| `StringBuilderTextOutputProvider` | appends `ToText()` to the buffer and records the table on a new `Tables` list, so a test asserts on rows rather than on padding |
| `TuiTextOutputProvider` | records the table in write order and raises `TableWritten` |

## `CommandTable`

New type in `DataFormatting/`, next to `TableFormatter`. `TableFormatter` is left alone —
it is public API and both tools use it.

```csharp
var table = new CommandTable("Work items");

table.AddColumn("Id").AsKey().AlignRight();
table.AddColumn("Title");
table.AddColumn("State");
table.AddColumn("Changed").WithFormat("yyyy-MM-dd");
table.AddColumn("Url").AsLink().Hidden();

table.AddRow(item.Id, item.Title, item.State, item.ChangedDate, item.WebUrl);

WriteTable(table);
```

And for the hand-written loops, which are the majority:

```csharp
WriteTable(CommandTable.From(repos, "Repositories")
    .Column("Name", x => x.Name)
    .Column("Id", x => x.Id).AsKey()
    .Column("Url", x => x.WebUrl).AsLink());
```

The shape:

- **`CommandTable`** — `Name`, `Columns`, `Rows`, `ToText()`.
- **`CommandTableColumn`** — `Name` (the heading), `Key` (what actions and JSON refer to;
  defaults to `Name` with spaces removed), `IsKey`, `IsLink`, `IsHidden`, `Alignment`,
  `Format`.
- **`CommandTableRow`** — `Values` (`object?[]`), `GetText(column)`, `Item` (the source
  object when built with `From()`, otherwise null).

Decisions inside that:

- **Cells are `object?`, not `string`.** Sorting a formatted date or a number as text gives
  the wrong order, and parsing display strings back into values is guesswork. A column
  formats its value for display; the value itself is what gets sorted and, later, what
  gets serialized. Converting from `TableFormatter` yields all-string cells, which sort as
  text — the same as today, and no worse.
- **`Key` is separate from `Name`.** Headings are display strings ("Ref Name", "Default
  Value") and change for cosmetic reasons. Something that refers to a column from outside
  the command should not break when a heading is reworded. Keys are matched with
  `ArgumentCollection.ArgumentNameComparer`, like every other name in the framework.
- **`IsHidden` columns are carried but not drawn in the list.** They appear in the detail
  view and are available to actions. An id or a URL that would waste list width still
  needs to travel.
- **`ToText()` renders through `TableFormatter`** using visible columns only, so there is
  one text layout, not two.
- **A whole table at a time.** No append-as-you-fetch in this version; see open questions.

## Row actions

A row action says: a row of this command's table can feed that command.

```csharp
[Command(Name = "listworkitems", Category = "Work Items")]
[RowAction("Show", Command = "getworkitem", Arguments = ["id={Id}"])]
[RowAction("Set state", Command = "setworkitemstate", Arguments = ["id={Id}"])]
public class ListWorkItemsCommand : AzureDevOpsCommandBase
```

This deliberately copies `[CommandAlias("deploy-prod", "environment=production")]`:
`name=value` strings, an attribute on the class, discovered by the registry scan. The one
addition is `{Key}`, replaced with that column's text for the selected row.

Why an attribute rather than `table.AddAction(...)` at run time:

- **It can be checked without running the command.** A run-time declaration on a table can
  only be validated by executing the command, which for azdoutil means a live server. An
  attribute lets `CommandRegistry.Problems` report an action whose target command does not
  exist — at registry build, with no instantiation, the same as a bad alias.
  `CommandAttributeUtility.GetArgumentProblems()` can go further and report an action that
  names an argument the target does not define, since it instantiates commands anyway.
- **It is declarative**, so it can travel in the `--json` schema if cmdui ever wants it.
  That is the argument that was made for `ArgumentRule` and it holds here.

What it cannot check statically is `{Id}` — columns only exist once a table is written. A
placeholder naming a column the table does not have **disables that action in the viewer
with the reason shown**, rather than failing the run.

**Arguments with the same name carry over automatically.** azdoutil commands share a set of
common arguments (configuration name, team project). When an action opens `getworkitem`
from a `listworkitems` run, any argument the target defines that was on the originating
command line is passed along unless the action sets it. Without this every `[RowAction]`
would repeat the same four mappings and one would always be forgotten. Stored configuration
needs no carrying — the target reads it the way it always does.

Other rules:

- `Table = "name"` on the attribute scopes an action to one table, for a command that
  writes several. Unset, it applies to every table the command writes.
- **Link columns get an "Open in browser" action for free.** No attribute needed; `AsLink()`
  is the declaration.
- **Copy** (the key value, or the whole row as tab-separated text) is always available,
  through the existing `Model/Clipboard`.
- The first `[RowAction]` is the default — what Enter does. With none declared, Enter opens
  the detail view.

Resolving an action produces a command plus a dictionary of preset arguments, which is
exactly what `TuiCommandForm.Open(options, assembly, command, presetArguments)` already
takes for `[CommandAlias]` presets. No new path into the form.

**Run or open the form?** If the target validates with the preset values, run it
immediately; otherwise open the form with those values filled in and the failures showing.
A second key opens the form regardless, for adding an optional argument first.

## The result viewer

### Model (`Model/`, no rendering)

- **`TuiOutputItem`** — what the provider collects becomes a list of items, each either a
  line or a table, in write order. `TuiOutputLine` stays as it is; `Lines` and
  `GetOutput()` keep working by flattening a table to its text.
- **`TuiResultTable`** — the view over one `CommandTable`: sort column and direction,
  filter text (through the existing `FuzzyMatch`, across visible columns), selected row,
  scroll offset, and `GetVisibleRows(height)`.
- **Column fitting** goes in `TuiLayout`: given the pane width, decide each column's width
  and which get truncated. Key column and short columns keep their width; the widest text
  column absorbs the squeeze; if it still does not fit, trailing columns drop out of the
  list and remain in the detail view.
- **`TuiRowAction`** — an action resolved against a row: target `TuiCommandItem`, preset
  arguments, `IsAvailable`, `UnavailableReason`.
- **`TuiNavigationStack`** — list → action → list is a stack. Going back shows the earlier
  table **without re-running it**; a refresh key re-runs the command line that produced it
  through `TuiCommandRunner`, which already runs from command-line tokens.

Everything a key press decides is a method on one of these. `TuiResultTable.MoveDown()`,
`.SortBy(column)`, `.SetFilter(text)`, `.GetActions()` are all testable with no console.

### Screen

`Screens/ResultTableScreen` is the first screen that needs its own key loop. A
`SelectionPrompt` cannot draw columns or take a sort key, so this reads keys from
`IAnsiConsole.Input` and redraws. That stays inside Spectre.Console and stays testable —
`TestConsole.Input.PushKey()` drives it.

It runs in the alternate screen buffer, so leaving the viewer puts the scrolling transcript
back exactly as it was. That keeps the rest of the interface unchanged: this is one
full-screen island, not a rewrite of the browse → form → run loop.

| Key | Does |
|---|---|
| up / down, PgUp / PgDn, Home / End | move |
| Enter | default action, or detail view when there is none |
| `a` | pick from all actions for this row |
| `d` | detail view: every column of the row, one per line, hidden ones included |
| `o` | open the link column in the browser |
| `/` | filter |
| `s` / `S` | sort by next column / reverse |
| `c` | copy |
| `r` | re-run and refresh |
| `?` | keys |
| Esc | back one level |

A footer shows the keys that apply right now, the row count, and the filter if one is set.

### Where it fits in a run

- **While the command runs**, a table is drawn inline as text in the stream, as it would be
  on a console. Nothing is interactive mid-run; the command may still be writing.
- **When the run ends** with at least one table and the console is interactive, the summary
  line offers the viewer. Several tables: pick one first.
- A long table is capped inline ("showing 20 of 500") so the transcript stays usable; the
  viewer has all of it.
- **Not interactive** — a test, a pipe — the table is text and nothing is offered. The same
  rule every other screen follows.

## Later: `--output json|csv`

Once commands write tables, the console provider could render them as JSON or CSV on
request, for every command at once. It is the obvious next step and it is **not in this
design's first version**, for two reasons that need deciding first:

- **The name collides.** Both tools already define `output`, `csv` and `json` as ordinary
  arguments on individual commands. Reserving any of those framework-wide makes those
  commands unreachable, which `CommandRegistry.Problems` would then report. It needs a name
  nobody uses, or an opt-in on `ICommandProgramOptions`.
- **Text on the result channel corrupts it.** A command that writes a heading with
  `WriteLine()` and then a table produces invalid JSON on stdout. This is the question
  CLAUDE.md records as OUT-1 and defers. The likely answer is that in a non-text format
  only tables reach stdout and other result text moves to the diagnostic channel, but that
  is a behavior change and should be made on purpose.

Typed cells are what make this worth doing later: numbers, booleans and dates serialize as
themselves instead of as display strings.

## Framework additions, in one place

Core (`src/Benday.CommandsFramework/`):

1. `DataFormatting/CommandTable.cs`, `CommandTableColumn.cs`, `CommandTableRow.cs`.
2. `ITextOutputProvider.WriteTable()` — default interface member.
3. `CommandBase.WriteTable()` — two overloads.
4. `StringBuilderTextOutputProvider.Tables`.
5. `RowActionAttribute`, `RowActionInfo`, and `CommandRegistration.RowActions`.
6. Registry and `GetArgumentProblems()` checks for action targets and argument names.

TUI (`src/Benday.CommandsFramework.Tui/`):

7. `TuiTextOutputProvider.WriteTable()`, `TableWritten`, `Items`.
8. `Model/TuiResultTable`, `TuiRowAction`, `TuiNavigationStack`; column fitting in
   `TuiLayout`.
9. `Screens/ResultTableScreen`, and the hand-off from `CommandRunScreen`.

Nothing is added to `IArgument` or `CommandInfo` in the first version, so cmdui needs no
change. If row actions are later put in the schema, `Models/ToolCommandInfo.cs` needs the
mirror property, per CLAUDE.md.

Default interface members and everything else here are available on netstandard2.1.

## Phasing

Each phase ships on its own.

1. **Tables in core** — done, except for the tools. `CommandTable`, `WriteTable`, the `TableFormatter` overload, the
   test provider's `Tables`. Console output unchanged. Convert the five `FormatTable()`
   call sites in the tools.
2. **Viewer, read-only** — done. Model, screen, sort, filter, detail, copy, open link. Already
   useful with phase 1 alone.
3. **Row actions** — done. The attribute, registry checks, argument carry-over, navigation
   stack, refresh.
4. **Convert the list commands** in azdoutil and slnutil from `WriteLine` loops to
   `CommandTable.From()`. This is where the tools actually get the feature, and it is work
   in those repositories, not this one.
5. **`--output`**, after the two questions above are settled.

## Open questions

1. **Attribute or run-time declaration for row actions?** This document recommends the
   attribute because it can be validated without running anything. The cost is that an
   action cannot depend on the data — "Complete" only for rows whose state is Active needs
   something more. A `When = "State=Active"` condition on the attribute would cover the
   common case and keep it declarative.
2. **Streaming rows.** A command that pages through a server could show rows as they
   arrive. That needs a begin/append/end shape on the provider and a viewer that tolerates
   a growing table. Left out until a command needs it.
3. **Hierarchy.** `listworkitemqueries` prints a tree, and work items have parents. A flat
   table with an indent level per row would cover it cheaply; a real tree is more.
4. **Actions on several rows.** Multi-select then one action, run once per row. The runner
   and the navigation stack can take it; the question is whether a form for N rows is one
   form or N.
5. **Should a command name a table as its "home" view?** That is what a tabbed interface
   would be built from — the tool declares a few commands to open on. Out of scope here,
   but the navigation stack should not make it harder.
6. **MCP.** azdoutil exposes an MCP server. Tables with typed cells are a better tool
   result than text; whether that server should read them is a question for that repo.

## Corrections found while implementing phase 1

- **`From()` returns a builder, not a table.** `.Column(...).AsKey()` has to apply `AsKey()` to
  the column just added and then go on taking columns, which a method on the column cannot do.
  `CommandTableBuilder<T>` converts implicitly to `CommandTable`, so
  `WriteTable(CommandTable.From(...).Column(...))` reads as designed.
- **A duplicate key throws, and so does a second `AsKey()` column.** The design did not say.
  Both are a mistake in the command, and whichever column was meant, something that refers to
  the key would get the wrong one.
- **Converting a `TableFormatter` has to invent keys.** `runsql` builds its headings from
  whatever the server returns, so they can repeat or be blank. The conversion keeps the
  headings and makes the keys unique (`id`, `id_2`, `Column3`) rather than throwing at a
  command that was working.
- **Right alignment is done before `TableFormatter` sees the text**, by padding the heading and
  the values on the left to the column's width. `TableFormatter` only pads on the right and is
  public API that both tools use, so it was left alone.
- **The five call sites in azdoutil and slnutil are not converted.** They reference the
  published package, so that waits for 6.1.0 to be on NuGet.
- **Core and Tui share a version** — the publish workflow refuses to release when they differ —
  so Tui is 6.1.0 as well, with nothing changed in it.

## Corrections found while implementing phase 2

- **The filter is not `FuzzyMatch`.** The design said it would be. Fuzzy matching finds a
  command from a few scattered letters, and against rows of data that matches nearly every
  row. The filter is whole words, all of which have to appear somewhere in the row's visible
  columns.
- **There is no `TuiOutputItem`.** The design had the provider's output become a list of
  items that are either a line or a table. Instead a table is recorded on `Tables` and its
  text is written to `Lines` as it always would have been. Nothing that reads `Lines` had to
  change, and the viewer only needs the tables.
- **The inline cap lives on the provider** (`InlineTableRowLimit`) and is only set when the
  console is interactive. Where the viewer cannot be opened, the transcript is the only copy
  of the rows and gets all of them.
- **The key column is never squeezed**, which the design implied and did not say. A GUID is
  often the widest column and is useless cut short.
- **Ctrl-C closes the viewer.** Not in the design. Left alone it ends the process from inside
  the alternate screen and the terminal stays there.
- **Only http and https addresses are opened.** Not in the design. A link column holds
  whatever the command read from a server, and handing arbitrary text to the operating
  system to open would run a program if the text named one.
- **`r` to re-run is not here.** It belongs with the navigation stack in phase 3, which is
  where a result knows the command line that produced it.
- **The detail view does not scroll.** Up and down move to the neighbouring row instead, and
  a row with more columns than fit says so. Worth revisiting if a real table hits it.
- **Opened from the form's run step only.** A table written by a command run some other way
  has nowhere to offer the viewer from yet.

## Corrections found while implementing phase 3

- **`When` was added.** The design had no way to offer an action on some rows only, and the
  first real example — close a work item — is wrong on a row that is already closed.
  `When = "State!=Closed"`, one column, equals or not equals, case ignored. A row that does
  not meet it does not list the action at all.
- **A broken action is listed, not hidden.** The design said a placeholder naming a missing
  column disables the action with the reason shown. The same now goes for a `When` naming a
  missing column and for a command that does not exist. Only a condition the row fails
  removes an action from the list.
- **Carry-over is what was typed, not what was set.** The design said "any argument that was
  on the originating command line". That is `TuiField.HasToBeTyped`, which already existed
  for the command-line preview, so a default and a stored configuration value are both left
  for the next command to work out for itself.
- **An action can run a `[CommandAlias]`**, and gets its preset values, under the action's
  own and over what was carried.
- **The viewer does not run anything.** `Show()` returns what was asked for and the
  navigator does it, because a run's transcript belongs on the ordinary screen. This is
  also what made the screen testable without a command to run.
- **The navigation stack is the call stack**, not a data structure. Nothing needed to walk
  it or show it; if a breadcrumb is ever wanted, that changes.
- **After a run from a row, a single table opens without asking.** After a run from a form
  it is still offered. With more than one table the chooser is shown either way.
- **Refresh replaces the result, not just the table**, so that with several tables the
  chooser afterwards lists the fresh ones. The table is found again by name when the name is
  unique and by position otherwise. A refresh that fails or writes no such table keeps the
  old one on screen.
- **`d` is the detail view** on every table, because enter is taken where there are actions.
- **Duplicate action names are per table.** `Show` on table A and `Show` on table B is two
  actions, not a mistake.
- **In the schema, and unused there.** `CommandInfo.RowActions` carries them in `--json`,
  already resolved, and cmdui mirrors them. cmdui cannot act on them until a tool can hand
  its tables over as data rather than text, which is phase 5. The schema version stayed at
  3: the property is additive, and a new version would lock out every installed cmdui.
- **Nothing confirms a destructive action.** Enter on a row runs the first action. A tool
  should not make its first action one that changes something; a command that prompts
  (`PromptForYesNo`) is asked through the interface as usual.
