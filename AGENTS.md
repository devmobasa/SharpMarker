# Repository instructions

## Foreground and fullscreen safety

- Never bring another app or window to the foreground, switch focus away from the user's current app, or interact with a fullscreen app without the user's explicit permission.
- Before any action that may steal focus, activate another window, launch or switch to an app, or interrupt the user's current fullscreen workflow, ask first.

## C# conventions

- Reuse the domain's named defaults and factories. Put shared defaults, identifiers, and format rules behind a descriptive name when their meaning is specific to the app or its data. For example, use `Scene.CreateFirstPage` for a new board's initial page.
- Use interpolated strings for text that combines literals and values. Keep protocol and persisted formats culture-invariant where needed, and use path APIs for paths.
- Write new standalone repository tools as C# runfiles. Keep Python out of official repository tools.

## Tests that guard caches and redactions

- Every cache, index, kept raster or partial repaint has a generated test (CsCheck) that runs random sequences of changes through it and compares each result with what a fresh instance makes from nothing. The reference shares no state with the code under test: build a new composer, painter or cache for each comparison, never a warm one. `MixedDamageTests` and `LiveInkDamageTests` are the models. Where Skia antialiases the same edge differently under another clip, turn antialiasing off in both and allow a few stray pixels, with the measured count in a comment; never allow a colour tolerance that would hide missing or stale content.
- Every output that can carry what lies beneath a page (overlay frames, exports, copies, captures, bundles and the text that recognition reads) has a row in a redaction output table: `RedactionOutputTests` in `Wayscriber.Rendering.Tests` for what the overlay shows and the files it writes, and in `Wayscriber.Services.Tests` for what the workers deliver. Each row checks that what a Secure or Black-out redaction hides changes nothing in the output. A new output adds a row; an output that shows the desktop as it was by choice says so in the table's summary. `RedactionRowTests` fails for a type of `Wayscriber.Services`, outside its previews, that uses `DocumentRaster` and is not named in the Services table, or that uses only `DocumentPdf` or `DocumentSvg` and is covered by neither table.

## Before running checks

- Rebuild `Wayscriber.slnx -c Release` before running `Wayscriber.Architecture.Tests` so `.CompilerArguments.rsp` files stay current.
- Update `tests/Wayscriber.Architecture.Tests/Baselines/state-machines.tsv` in the same commit when adding, moving, or changing a state machine or its writer.
- Add new user-facing strings to both the English and Simplified Chinese catalogues, or allow-list non-UI strings in `tools/Wayscriber.Tooling/I18n/non-ui.allowlist.tsv` via `smtool i18n inventory --file <path>` (or `--file <new> --moved-from <old>` for moved files).
- Historical tool and diagnostic prefixes (`smtool`, `smproof`, `SMSTYLE*`) remain unchanged even though the product is Wayscriber.

## C# readability

Follow `.editorconfig` and run `dotnet format whitespace` before completing a work package.
The build enforces braces (IDE0011/SMSTYLE001), blank lines between members (SMSTYLE002), a 160-character C# line limit (SMSTYLE003), a blank line after an `if` block before the next statement (SMSTYLE004), and refusal of readability suppression attributes (SMSTYLE005).
`dotnet format` does not wrap or join lines, so apply the step, chain and argument layout below by hand; Rider keeps the line breaks you type and wraps only what is too long, so it does not apply that layout for you. Multiline raw-string fixture payloads and the exact vendor paths below are excluded from layout checks. Generated code is analyzed too.

- Write a method as a list of short steps, with a blank line between steps. A block (`if`, loop, `using`, `try`) or a statement that needs more than one line is a step of its own. Short one-line statements (up to about 100 characters) that follow each other and do one job share one step with no blank line between them, even when each one calls a different method, for example `var index = 0;` and `var count = 0;`, or `ValidateIndexing( options.Indexing );`, `ValidateRanking( options.Search?.Ranking );` and `ValidateAi( options.Ai );`. A run of one-line calls to the same method, such as several `Assert.Equal( … )`, stays together even when a line is longer. Argument guards such as `ArgumentNullException.ThrowIfNull( options );` are their own step, and a `return` or `throw` has a blank line before it. A variable stays directly above the `if`, `for` or `foreach` that uses it. Do not replace readable steps with a dense expression just to save lines.
- Lines that set up one object are one step, and whatever comes next is another, even when every line is short: do not run a whole method together because each line fits. Where a method builds several things in turn, head each group with a short comment naming it, and give the line that hands the object over, such as adding it to a panel, a step of its own:

  ```csharp
  var prefix = scope == SaveScope.Styles ? EditorNames.StylesConflict : EditorNames.Conflict;

  // discard
  var discard = Action( _text.Editor.DiscardAndReload );
  discard.Name = prefix + EditorNames.DiscardSuffix;
  discard.Click += async ( _, _ ) => await DiscardAsync( scope );

  panel.Children.Add( discard );

  // overwrite
  var overwrite = Action( _text.Editor.Overwrite );
  overwrite.Name = prefix + EditorNames.ReplaceSuffix;
  overwrite.Click += async ( _, _ ) => await SaveAsync( close: false, overwrite: true, scope: scope );

  panel.Children.Add( overwrite );
  ```

- Write each statement on its own line. Do not compress assignments, declarations, guards or returns onto one line, or declare several independent locals in one declaration.
- Assign or deserialize a value first, then check it for null in a separate braced `if` that throws, directly below the assignment, followed by a blank line. Do not use `?? throw` or other throw expressions.
- Use braces for every control-flow body (`if`, `else`, `for`, `foreach`, `while` and the others), and expand block bodies onto separate lines. Short expression-bodied members are fine when they express one simple operation and fit on one line.
- Put a blank line after each complete block (`if`/`else`, loop, `using`, `try`) before the following statement.
- Put a blank line between methods or distinct member groups, and around local helper declarations.
- When an expression needs more than one line (a split `?:`, an awaited conditional, a long LINQ chain, a large initializer, a calculation), move it into a small private method with a clear name. The calling method then reads as one named call per step:

  ```csharp
  var session = await LoadSessionAsync( path, cancellationToken )
      .ConfigureAwait( false );
  ```

  Keep trivial one-liners inline; do not add indirection for its own sake. Keep orchestration methods thin.
- When a condition combines several checks or calculations, move it into a small predicate method that says what it checks, for example `if ( IsHandleUnderPointer( handle, pointer ) )`. Do the same for a long LINQ chain: `var ordered = OrderByLayer( shapes );`.
- A method that returns `bool` says which way it answers (`IsExpired`, never `CheckExpiry`). A method longer than about 60 lines usually needs named steps.
- A method named `Is…`, `Has…`, `Can…` or `Should…` only checks and never changes state. A helper that adds, removes, increments or does I/O is named as an action, for example `TryAddUniqueId`. Extract a helper only when it names a real step: no numbered or `Variant2` helpers, no pass-through wrappers, no identical twins, no helper that takes a dozen parameters just to move code, and do not split one compound guard into many identical branches.
- Prefer `if`/`else` to `?:`. A short `?:` that fits on one line is fine, for example in an argument; never nest it or split it over lines.
- Use patterns instead of chained comparisons of one value: `x is { Kind: K, Value: > 0 }`, `mode is RedactionMode.Blur or RedactionMode.Pixelate`, `value is not null`.
- Put each call of a chain on its own line, with a line break before the first call; `.ConfigureAwait( false )` goes on its own line too. A single call stays on one line, and a property read after a call stays on that call's line, for example `Switched( id ).Refusal`.
- An object or collection initializer with up to three members stays on one line when it fits; otherwise put one member per line. Put each arm of a switch expression on its own line.
- Keep arguments and parameters on one line while they fit in 160 characters (`max_line_length`); wrap them only when the line is longer. Never put one argument or parameter per line in a short call or signature.
- No magic strings or numbers. A literal becomes a named `const` in a static class when more than one place must agree on it, or when its meaning does not show where it is used (a limit, a default, a wire name). A constant that one file uses stays in that file; names that several files of a project share go in a static class in that project. Names that several projects share go in the lowest project that all of them may reference under the project dependency rules that the compiler and the architecture tests enforce: `Wayscriber.Domain` for drawing-model values, `Wayscriber.Config` for settings, storage and file-format names (the Configurator cannot reference Interaction or Rendering). Do not add a project reference only to reach a constant. Use nested static classes when that reads better than a new file. Build validation messages from the same constants; do not repeat the numbers as text. User-facing text and external names (environment variables, protocol and D-Bus names, other programs' JSON fields and command-line arguments) may stay literal.
- Name each constant by what the value means where it is used, with its unit (`TokenBytes`, `ConnectTimeoutSeconds`, `MaximumPreviewMiB`). Never reuse a constant only because its number matches; two meanings get two names. A literal with no meaning of its own (`0`, `1`, `+ 2`) stays literal, and so does a token in the one table that defines it. Migrations and stored-format readers keep their original literal values. Tests assert wire and stored values as literals, so that an accidental change to a constant fails a test; test setup may use constants. Do not add a constant whose name only repeats its value and that is used once, such as `F4 = "F4"`; write the value where it is used. When you change a method that uses such a constant, put the value back inline, unless the text inventory then asks for a new allow-list row. Do not sweep other files for this.
- Constants are for values our own code must agree on: ids, keys, our own CLI flags and wire tokens, executable names, and paths. Another program's flags (`git --no-pager`, `systemctl --user`) stay literals in its argument list, so the list reads like the command line it builds. When a framework value is not a `const` (`Uri.UriSchemeHttps`), add a `const` instead of turning a pattern into chained comparisons.
- Delete unused parameters, variables, properties, fields and methods, and update the callers. Serialized members, members bound from Avalonia XAML and members used through reflection count as used; interface implementations and overrides keep their signatures.
- Keep handwritten C# files around 400–500 total lines, with a maximum of 500. Split them by responsibility before they exceed that limit. Move a concern into a class of its own first; use a partial file only when the concern needs the same private state. This limit includes tests and tooling; the vendor exclusions below still apply.
- A class, including all its partial files, has at most 1,500 declaration lines and 30 instance fields, where an auto-property of a class counts as a field and a record's properties do not. Nested classes have their own field budgets; static fields and constants do not count. Fields of a text class (a name that ends with `Text`, with only read-only or `string` fields) do not count, and get-only and `init` auto-properties never count in a class with such a name. `SourceSizeTests` checks these budgets and the 500-line file cap over `src`, `tests` and `tools`. Existing class offenders are recorded in `tests/Wayscriber.Architecture.Tests/Baselines/class-sizes.tsv`; a row is a ceiling, rounded up to the next 50 lines. Raise it only when the change needs it and say why in the commit message. Lower it when the class is more than 100 lines under it, and remove it when the class is back within the budget. File-local classes and classes in different projects have separate budgets.
- A class takes the things it uses, not the whole `InteractionRuntime`. Add an interface only when two classes implement it. For an exception, add a row to `tests/Wayscriber.Architecture.Tests/Baselines/runtime-receivers.tsv` or raise the limit in `RuntimeReceiverTests`, and give the reason in the commit message.
- In `Wayscriber.Interaction` the folders `Names`, `Input`, `Localization`, `Widgets`, `Operations` and `Runtime/Core` are the base. They use no feature folder and not `Runtime/Host`. `InteractionFolderTests` checks this without exceptions.
- A check is never met by deleting a comment that is still true, or by a new partial file alone. When a limit stops a change, move a concern out, or change the baseline row and give the reason in the commit message.
- After formatting, read the diff. The formatter enforces the mechanics; you check that each method reads as clear steps. Preserve deliberate blank lines when editing or formatting.
- In tests, arrange, act and assert are separate steps.
- On the render and input paths that the frame-time and allocation budgets cover, an extracted helper must not allocate: no new closures, iterators or LINQ per frame.

Apply these rules to handwritten production code, tests and tooling. The only vendor exclusions are the exact repository paths `vendor/Avalonia.Unicode/` and `tools/Wayland.SourceGenerator/`. Keep vendored sources unchanged. The build formats emitted compiler sources in obj before the final analyzed compilation; never edit those outputs manually. Projects that run source generators opt into two-pass formatting via `<WayscriberGeneratesFormattedSources>true</WayscriberGeneratesFormattedSources>`, while zero-generator projects compile in a single pass and fail on unformatted emissions. Handwritten files must not claim generated status via markers, attributes or generated filenames, or suppress SMSTYLE/IDE0011 through pragmas, attributes, NoWarn or editor settings. Architecture tests enforce those guards.

### Refactoring

- A readability refactor changes no behaviour. Report a bug you find separately instead of fixing it in the same change.
- Keep public signatures, persisted and protocol formats, the order of side effects, exception and cancellation behaviour, and `try`/`catch` boundaries as they are.
- When a loop body becomes its own method, keep the null or empty guard that the loop condition used to provide.
- Keep comments that explain intent, invariants or edge cases, and move them with the code they describe.

### Priorities

- Correctness, then readability and maintainability, then performance, then code length. The frame-time and allocation budgets are tests, so they count as correctness.
