using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Pickers;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>
/// Pen feel, as Wayscriber's: how much the next strokes are smoothed and how readily the Shape Pen sees shapes. Both are saved in the
/// config, the keys the Configurator edits, so new sessions start from them; smoothing also changes this session's pens.
/// </summary>
internal sealed partial class InteractionRuntime
{
    private PenFeelContext? _penFeel;

    internal PenFeelContext PenFeelView => _penFeel ??= new( this );

    internal bool PenFeelOpen => State.Surfaces.Contains( PenFeelSurface.SurfaceId );

    /// <summary>Opens the popover under the chip, or under the toolbar's middle when the chip moved into "More styles…".</summary>
    internal Outcome OpenPenFeel( Rect2? anchor )
    {
        if ( State.Config.Toolbar.StrokeControls != ToolbarStrokeControls.Panel )
        {
            return Outcome.Consumed;
        }

        var outcome = Text.FinishText( keep: true, exit: false );
        var size = State.Viewport.Size;
        var chip = anchor ?? new Rect2( size.Width / 2 - 46, 56, size.Width / 2 + 46, 98 );

        return outcome.Combine( Chrome.OpenContextSurface( new PenFeelSurface( PenFeelView, chip ) ) );
    }

    internal Outcome SetPenSmoothing( int level )
    {
        level = Math.Clamp( level, 0, 6 );
        if ( State.Session.Tools.SmoothingPasses != level )
        {
            Publisher.Publish( State.Session with { Tools = State.Session.Tools with { SmoothingPasses = level } } );
        }

        return SaveDrawing( State.Config.Drawing with { SmoothingPasses = level } );
    }

    internal Outcome SetShapeDetection( int level ) => SaveDrawing( State.Config.Drawing with { RecognitionSensitivity = Math.Clamp( level, 0, 4 ) } );

    private Outcome SaveDrawing( DrawingConfig drawing )
    {
        if ( drawing == State.Config.Drawing )
        {
            return Outcome.Consumed;
        }

        State.Config = State.Config with { Drawing = drawing };

        return Outcome.With( new SaveConfiguration( State.Config ) );
    }
}
