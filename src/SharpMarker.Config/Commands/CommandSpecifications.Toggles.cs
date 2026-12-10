using System.Collections.Immutable;

namespace SharpMarker.Config;

/// <summary>
/// Commands that switch one state on or off carry labels for what running them does next. The palette, the right-click menu and the tray
/// show the label for the current state; Help, Quick help, Settings and <c>--list-commands</c> keep the stable label. Every toggle is also
/// found by "toggle" and 切换 in either language, whatever its labels say: invariant aliases, searched and never shown, so that no
/// catalogue's keyword bags change.
/// </summary>
public static partial class CommandSpecifications
{
    private static ImmutableArray<CommandSpecification> WithToggleLabels( ImmutableArray<CommandSpecification> commands )
    {
        var labels = ToggleLabelsById( );

        return [.. commands.Select( command => WithCommandToggle( command, labels ) )];
    }

    private static CommandSpecification WithCommandToggle( CommandSpecification command, Dictionary<string, ToggleLabels> labels )
    {
        if ( labels.TryGetValue( command.Id.Value, out var toggle ) )
        {
            return WithToggle( command, toggle );
        }

        return command.Toggle is { } own ? WithToggle( command, own ) : command;
    }

    private static CommandSpecification WithToggle( CommandSpecification command, ToggleLabels toggle ) =>
        command with { Toggle = toggle, InvariantAliases = WithWords( command.InvariantAliases, LocalNames.ToggleAliases ) };

    /// <summary>Space-separated <paramref name="words"/> with each of <paramref name="added"/> after them, unless they already have it.</summary>
    private static string WithWords( string words, string added )
    {
        var present = words.Split( ' ', StringSplitOptions.RemoveEmptyEntries );
        var missing = added
            .Split( ' ', StringSplitOptions.RemoveEmptyEntries )
            .Except( present, StringComparer.Ordinal );

        return string.Join( ' ', present.Concat( missing ) );
    }

    private static Dictionary<string, ToggleLabels> ToggleLabelsById( ) => new( StringComparer.Ordinal )
    {
        [CommandIds.ToolbarToggleToolbar] = new( "Show toolbar", "Hide toolbar" ),
        [CommandIds.PresentToggleStatusBar] = new( "Show status bar", "Hide status bar" ),
        [CommandIds.PresentToggleFloatingBadge] = new( "Show floating board/page badge", "Hide floating board/page badge" ),
        [CommandIds.PresentToggleZoomChip] = new( "Show zoom pill", "Hide zoom pill" ),
        [CommandIds.PresentTogglePresenterTimer] = new( "Show presenter timer", "Hide presenter timer" ),
        [CommandIds.PresentPausePresenterTimer] = new( "Start presenter timer", "Pause presenter timer" ),
        [CommandIds.PresentToggleInputHud] = new( "Show input HUD", "Hide input HUD" ),
        [CommandIds.PresentToggleClickHighlights] = new( "Show click highlights", "Hide click highlights" ),
        [CommandIds.PresentToggleLaserPointer] = new( "Turn on laser pointer", "Turn off laser pointer" ),
        [CommandIds.PresentToggleHighlightPointer] = new( "Turn on highlight pointer", "Turn off highlight pointer" ),
        [CommandIds.PresentToggleSpotlight] = new( "Turn on spotlight", "Turn off spotlight" ),
        [CommandIds.PresentTogglePresenterMode] = new( "Enter presenter mode", "Exit presenter mode" ),
        [CommandIds.PresentToggleFocusMode] = new( "Enter focus mode", "Exit focus mode" ),
        [CommandIds.PresentTogglePassthrough] = new( "Turn on passthrough", "Turn off passthrough" ),
        [CommandIds.PresentPassthroughDrawToggle] = new( "Draw while passing through", "Stop drawing while passing through" ),
        [CommandIds.PresentToggleStrokeHalo] = new( "Turn on halo around ink", "Turn off halo around ink" ),
        [CommandIds.PresentToggleSmartGuides] = new( "Turn on smart guides", "Turn off smart guides" ),
        [CommandIds.ZoomToggleFreeze] = new( "Freeze screen", "Go live" ),
        [CommandIds.ZoomToggleFreezeMonitor] = new( "Freeze this monitor", "Go live" ),
        [CommandIds.ZoomToggleZoomLock] = new( "Lock zoom", "Unlock zoom" ),
        [CommandIds.BackgroundToggleWhiteboard] = new( "Go to whiteboard", "Leave whiteboard" ),
        [CommandIds.BackgroundToggleBlackboard] = new( "Go to blackboard", "Leave blackboard" ),
        [CommandIds.BoardsPinBoard] = new( "Pin board", "Unpin board" ),
        [CommandIds.ToolShapePen] = new( "Shape Pen tool", "Return to pen" ),
        [CommandIds.ToolEraserMode] = new( "Use pixel eraser", "Use object eraser" ),
        [CommandIds.StyleTextBold] = new( "Bold", "Not bold" ),
        [CommandIds.StyleTextItalic] = new( "Italic", "Not italic" ),
        [CommandIds.StyleTextHalo] = new( "Turn on text halo", "Turn off text halo" ),
        [CommandIds.StyleToggleFill] = new( "Turn on fill", "Turn off fill" ),
        [CommandIds.ArrowToggleNumberedArrows] = new( "Turn on numbered arrows", "Turn off numbered arrows" )
    };
}

file static class LocalNames
{
    internal const string ToggleAliases = "toggle 切换";
}
