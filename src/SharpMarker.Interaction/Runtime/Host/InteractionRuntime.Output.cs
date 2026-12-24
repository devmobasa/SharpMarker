using SharpMarker.Domain;
using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>A display-owner request, deferred until protocol dispatch has ended.</summary>
public sealed record FocusOutput( bool Next ) : Effect;

internal sealed partial class InteractionRuntime
{
    private void TellOutputMoveRefusal( string notice )
    {
        State.Notices.Tell( notice );
        var review = State
            .Surfaces.Items.OfType<ReviewSurface>( )
            .FirstOrDefault( );

        review?.Tell( notice );
    }

    /// <summary>An operation tied to the monitor runs, or a screen question is open there, which a move would cancel with its marks.</summary>
    internal bool IsOutputMoveBusy( ) => Publisher.Question is not null ||
                                       State.Operations.IsHeld( OperationHold.Document | OperationHold.Overlay ) ||
                                       State.Freeze.Capturing ||
                                       State.Operations.IsBusy( OperationSlot.RedactionFreeze ) ||
                                       State.Operations.IsBusy( OperationSlot.ColorSample ) ||
                                       State.Operations.IsBusy( OperationSlot.ShapeClipboard ) ||
                                       State.Operations.IsBusy( OperationSlot.TextRecognition ) ||
                                       State.Operations.IsBusy( OperationSlot.ReviewDelivery );

    /// <summary>
    /// A menu, palette, picker, dialog or editor keeps the toolbar on its monitor; a tip or a toast that takes no keys and closes on its own
    /// does not, and moving the toolbar closes it.
    /// </summary>
    internal static bool HoldsTheToolbar( ISurface surface ) =>
        (surface.Traits & (SurfaceTraits.Modal | SurfaceTraits.AcceptsKeys | SurfaceTraits.AcceptsText | SurfaceTraits.DismissOnOutsidePress |
                           SurfaceTraits.Context)) !=
        SurfaceTraits.None;

    /// <summary>The session is shown across several monitors for the first time: its canvas is anchored where that showing opened.</summary>
    internal void AnchorCanvas( Point2 origin )
    {
        if ( State.Session.CanvasAnchor is null )
        {
            Publisher.Publish( State.Session with { CanvasAnchor = origin } );
        }
    }

    /// <summary>
    /// Nothing ties the toolbar to its monitor: no press or gesture, text edit, menu, panel or dialog, and no zoom or freeze of that
    /// monitor's own desktop. A freeze of every monitor at 100% goes with the toolbar, so it does not hold it.
    /// </summary>
    internal bool CanFollowPointer( ) => !Canvas.HasGesture && CanPressElsewhere( ) &&
                                         (IsFrozenEverywhere( ) || State.Viewport.Frozen is null && !State.Freeze.HeldByUser);

    /// <summary>Every monitor is frozen, each into a tile the toolbar takes along to it.</summary>
    private bool IsFrozenEverywhere( ) => State.Viewport.Frozen is { Tiles.IsEmpty: false };

    /// <summary>
    /// Nothing on the toolbar's monitor holds a press: no captured press or touch gesture, text edit, menu, panel or dialog, and its view is
    /// at 100%, so a press on another monitor lands where it was made, including further points of a freeform polygon. A freeze leaves the
    /// other monitors drawing, over their own frozen desktops when every monitor froze.
    /// </summary>
    internal bool CanPressElsewhere( ) => !TouchInput.Recognizing && Router.Captured is null &&
                                        Router.TextInput is null &&
                                        State.Surfaces.Items.All( surface => Permanent( surface ) || !HoldsTheToolbar( surface ) ) &&
                                        State.Viewport.Zoom == 1;

    /// <param name="keepNotices">The toolbar moves between monitors of one showing: notices and tips that hold nothing stay and move with it.</param>
    internal Outcome PrepareOutputMove( bool keepNotices = false )
    {
        var result = Playback
            .Stop( tell: false )
            .Combine( EndInProgress( InProgress.StylePreview | InProgress.ImageCrop | InProgress.Text | InProgress.Capture, "Monitor changed" ) )
            .Combine( Handle( new FocusChanged( State.Clock.Timestamp, true, true, false ) ) );

        SettleView( );
        var transient = State
            .Surfaces.Items.Where( surface => !Permanent( surface ) && (!keepNotices || HoldsTheToolbar( surface )) )
            .ToArray( );

        foreach ( var surface in transient )
        {
            State.Surfaces.Remove( surface.Id );
        }

        Dodges.Rest( State.Surfaces );

        return result;
    }
}
