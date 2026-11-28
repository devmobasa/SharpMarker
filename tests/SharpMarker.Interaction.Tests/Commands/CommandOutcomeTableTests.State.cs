using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The values the other columns leave out, so that two commands that both change "tools" or both save the toolbar still read apart: the
/// Pen's and the highlighter's style, the text, polygon, arrow and redaction defaults, the stamp, smoothing and last fill, the toolbar, the
/// status line and badges, the halo, colour profile, palette and preset, the eraser, the view, the spotlight, the pointer mode, the next
/// note's colour and the presenter timer's chip.
/// </summary>
public sealed partial class CommandOutcomeTableTests
{
    private static string[] Values( Scenario s )
    {
        var state = s.App.State;
        var tools = state.Session.Tools;
        var view = state.Viewport;
        var preset = state.StyleLibrary.Presets.FirstOrDefault( item => item.Id == state.StyleLibrary.ChosenPreset )?.Name ?? "-";

        return
        [
            "pen=" + StyleText( tools.StyleFor( Tool.Pen ) ),
            "highlighter=" + StyleText( tools.StyleFor( Tool.Highlighter ) ),
            "text=" + tools.Text.Family + " " + Number( tools.Text.Size ),
            "polygon=" + tools.Polygon.Kind + " " + tools.Polygon.Sides,
            "arrow=" + tools.Arrow.Style + " " + tools.Arrow.Heads + (tools.Arrow.Numbered ? " numbered" : ""),
            "redaction=" + tools.Redaction.Mode + " " + tools.Redaction.Area + " " + Number( tools.Redaction.Strength ),
            "stamp=" + tools.StampGlyph,
            "smoothing=" + tools.SmoothingPasses,
            "fill=" + (tools.LastFill?.ToHex( ) ?? "-"),
            "toolbar=" + ToolbarText( state.Toolbar ),
            "status=" + state.StatusVisible,
            "badge=" + state.FloatingBadgeVisible,
            "zoom-pill=" + state.ZoomPillVisible,
            "halo=" + state.StrokeHalo,
            "profile=" + state.RenderProfileId,
            "palette=" + state.StyleLibrary.ChosenPalette,
            "preset=" + preset,
            "eraser=" + state.EraserMode + " " + state.EraserShape,
            "view=" + Number( view.Zoom ) + (view.Locked ? " locked" : "") + (view.Frozen is null ? "" : " frozen"),
            "spotlight=" + Number( state.SpotlightMagnification ),
            "pointer=" + s.App.PresentationMode,
            "note=" + state.NextNoteColor.ToHex( )
        ];
    }

    /// <summary>The values that differ after the command, the timer chip last, as they are then; a dash when none does.</summary>
    private static string ValueChanges( string[] before, string[] after, string timerBefore, string timerAfter )
    {
        var changed = after
            .Where( ( value, index ) => value != before[index] )
            .ToList( );

        if ( timerAfter != timerBefore )
        {
            changed.Add( timerAfter );
        }

        return changed.Count == 0 ? "-" : string.Join( "; ", changed );
    }

    /// <summary>
    /// The presenter timer's chip as the frame shows it, its time and phase, or none while it is hidden. It is read from a frame built after
    /// the command, never before, so building it cannot change what the command finds.
    /// </summary>
    private static string TimerOf( Scenario s )
    {
        var chip = s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<TimerVisual>( )
            .SingleOrDefault( );

        return "timer=" + (chip is null ? "-" : chip.Label + " " + chip.Phase);
    }

    private static string ToolbarText( ToolbarConfig toolbar )
    {
        var hidden = toolbar.Visible ? "" : " hidden";

        return toolbar.Layout + " " + toolbar.Display + hidden + " at " + Number( toolbar.PositionX ) + "," + Number( toolbar.PositionY );
    }

    private static string StyleText( Style style )
    {
        var fill = style.Fill?.ToHex( ) ?? "-";

        return style.Stroke.ToHex( ) + "/" + Number( style.Width ) + "/" + Number( style.Opacity ) + "/" + fill;
    }

    private static string Number( float value ) => value.ToString( "0.##", CultureInfo.InvariantCulture );
}
