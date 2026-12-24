using System.Collections.Immutable;

namespace SharpMarker.Config;

[Flags]
public enum CommandVisibility
{
    None = 0,
    Palette = 1,
    Menu = 2,
    Toolbar = 4,
    Help = 8
}

/// <summary>
/// UI-free command metadata shared by the overlay catalogue and companion editor. Each trait defaults to what most commands do, so a row
/// names only the traits it differs in.
/// </summary>
public sealed record CommandSpecification(
    CommandId Id,
    string Name,
    string Label,
    CommandCategoryId CategoryId,
    string Keywords,
    ImmutableArray<string> DefaultBindings,
    CommandVisibility Exposure )
{
    /// <summary>The command runs while text is being typed; the others are refused until the typing ends.</summary>
    /// <summary>The default binding acts only in the canvas text editor; custom bindings use the ordinary command context.</summary>
    public bool TextEditingShortcut { get; init; }

    public bool AllowDuringTextInput { get; init; }

    /// <summary>The command's keys run it while Help is open.</summary>
    public bool AllowWhenHelpVisible { get; init; }

    /// <summary>The command takes keys: the configuration may bind it, and the daemon may run it by name.</summary>
    public bool Bindable { get; init; } = true;

    /// <summary>A held key runs the command again on each repeat.</summary>
    public bool Repeatable { get; init; }

    /// <summary>
    /// The command's keys run it through a surface that forwards the keys it does not take, such as the radial menu or Pen feel, without
    /// closing that surface first.
    /// </summary>
    public bool Forwarded { get; init; }

    /// <summary>What Help shows as the command's keys instead of its bindings, such as a drag or the scroll wheel; none for most.</summary>
    public string? HelpBindingOverride { get; init; }

    public string Category { get; init; } = CommandGroups.Caption( CategoryId );

    public string Description { get; init; } = "";

    /// <summary>Recovery words that remain searchable in every catalogue.</summary>
    public string InvariantAliases { get; init; } = "";

    public bool ShowInHelpWithoutBinding { get; init; }

    /// <summary>The command cannot run without a value supplied by a panel or editor.</summary>
    public bool RequiresValue { get; init; }

    /// <summary>The command works on the toolbar, so a disabled toolbar refuses it, though a toolbar key may still leave a chrome mode.</summary>
    public bool NeedsToolbar { get; init; }

    /// <summary>The command acts on the selected objects, so it is refused while nothing is selected; a screenshot of a selection does not.</summary>
    public bool NeedsSelection { get; init; }

    /// <summary>
    /// The command is refused while something is composed, drawn or held, and while an operation, a modal panel, the board editor or the
    /// board peek is open.
    /// </summary>
    public bool NeedsSettledInput { get; init; }

    /// <summary>A two-state command's labels for what it does next, shown by the palette, the right-click menu and the tray.</summary>
    public ToggleLabels? Toggle { get; init; }
}

[Flags]
public enum BindingModifiers : byte
{
    None = 0,
    Ctrl = 1,
    Shift = 2,
    Alt = 4,
    Super = 8
}

public readonly record struct BindingChord( string Key, BindingModifiers Modifiers );

/// <summary>
/// A parsed binding. <paramref name="Display"/> is its canonical text, which reads back as the same binding and is what the file keeps;
/// <see cref="Label"/> is the form shown to people, which differs only for the side mouse buttons.
/// </summary>
public readonly record struct ParsedBinding( BindingChord Chord, string Display )
{
    public string Label => MouseButtonNames.ToLabel( Display );
}

public enum BindingIssueKind
{
    UnknownCommand,
    UnsupportedBinding,
    Collision
}

/// <summary>
/// One binding diagnostic. <c>Command</c> is the command whose binding is affected; a collision also names the command that
/// keeps the chord in <c>Winner</c>. <c>Binding</c> keeps the supplied or canonical chord; display owners select their own text.
/// </summary>
public sealed record BindingIssue( BindingIssueKind Kind, CommandId Command, string Binding, CommandId? Winner = null, bool WinnerExplicit = false );

public static class BindingValidation
{
    public static ImmutableArray<string> Issues( AppConfig config, bool includeCollisions = true ) =>
    [
        .. Diagnose( config, includeCollisions )
            .Select( FormatDiagnostic )
    ];

    /// <summary>The same checks as <see cref="Issues"/>, with each issue tied to the commands it concerns.</summary>
    public static ImmutableArray<BindingIssue> Diagnose( AppConfig config, bool includeCollisions = true )
    {
        var issues = ImmutableArray.CreateBuilder<BindingIssue>( );
        var owners = new Dictionary<BindingChord, CommandId>( );
        var commands = CommandSpecifications.ById;
        foreach ( var id in config.Keybindings.Keys.Where( id => !commands.ContainsKey( id ) ) )
        {
            issues.Add( new( BindingIssueKind.UnknownCommand, id, "" ) );
        }

        var configured = config
            .KeybindingOrder.Concat( config.Keybindings.Keys.OrderBy( id => id.Value, StringComparer.Ordinal ) )
            .Distinct( );

        var order = configured
            .Where( commands.ContainsKey )
            .Select( id => commands[id] )
            .Concat( CommandSpecifications.All.Where( command => !command.DefaultBindings.IsDefaultOrEmpty ) )
            .DistinctBy( command => command.Id );

        foreach ( var command in order )
        {
            var chords = config.Keybindings.TryGetValue( command.Id, out var custom ) ? custom : command.DefaultBindings;
            foreach ( var text in chords )
            {
                if ( !command.Bindable || !KeybindingSyntax.TryParse( text, out var parsed, out _ ) )
                {
                    issues.Add( new( BindingIssueKind.UnsupportedBinding, command.Id, text ) );

                    continue;
                }

                if ( owners.TryGetValue( parsed.Chord, out var owner ) && owner != command.Id )
                {
                    if ( includeCollisions && !IntentionalDefaultGroup( config, parsed.Display, owner, command.Id ) )
                    {
                        issues.Add( new( BindingIssueKind.Collision, command.Id, parsed.Display, owner, config.Keybindings.ContainsKey( owner ) ) );
                    }
                }
                else
                {
                    owners[parsed.Chord] = command.Id;
                }
            }
        }

        return issues.ToImmutable( );
    }

    /// <summary>Canonical English for command-line diagnostics. Display owners format the structured issue with their selected catalogue.</summary>
    public static string FormatDiagnostic( BindingIssue issue )
    {
        if ( issue.Kind == BindingIssueKind.UnknownCommand )
        {
            return "Unknown command: " + issue.Command.Value;
        }

        var command = CommandSpecifications.ById[issue.Command];
        if ( issue.Kind == BindingIssueKind.UnsupportedBinding )
        {
            return command.Label + ": unsupported binding '" + issue.Binding + "'";
        }

        var winner = CommandSpecifications.ById[issue.Winner.GetValueOrDefault( )];
        var kind = issue.WinnerExplicit ? "explicit" : "default";

        return MouseButtonNames.ToLabel( issue.Binding ) + ": " + command.Label + " conflicts with " + winner.Label +
               "; " + winner.Label + " wins (" + kind + " binding)";
    }

    private static bool IntentionalDefaultGroup( AppConfig config, string binding, CommandId first, CommandId second ) =>
        !config.Keybindings.ContainsKey( first ) &&
        !config.Keybindings.ContainsKey( second ) &&
        CommandSpecifications.SharesDefaultChord( binding, first, second );
}
