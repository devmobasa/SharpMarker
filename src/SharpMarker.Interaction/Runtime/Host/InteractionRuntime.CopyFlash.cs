using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Text;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>
/// The copy flash, once a copy has succeeded: around the shapes Copy, Cut or Copy as image took, the region Copy text from screen read, and
/// the region a capture copied to the clipboard: a picked region, a reviewed crop or the whole output. It shows with the setting on, on the
/// page the copy was made on, while no modal surface is open, and never for a capture that closes the overlay.
/// </summary>
internal sealed partial class InteractionRuntime
{
    /// <summary>
    /// For each slot whose copy is under way, its operation and what that flashes once it succeeds: a capture's or a read's result carries no
    /// region, and Copy as image's no shapes.
    /// </summary>
    private readonly Dictionary<OperationSlot, (OperationId Operation, CopyFlashTarget Target)> _copyFlashes = [];

    /// <summary>Remembers what <paramref name="operation"/> flashes once it has copied; nothing for no target.</summary>
    private void AwaitCopyFlash( OperationSlot slot, OperationId operation, CopyFlashTarget? target )
    {
        _copyFlashes.Remove( slot );
        if ( target is not null )
        {
            _copyFlashes[slot] = (operation, target);
        }
    }

    /// <summary>Remembers the shapes Copy, Cut or Copy as image is taking, where the selection frame shows them.</summary>
    private void AwaitShapesFlash( OperationId operation, ImmutableArray<Shape> shapes ) =>
        AwaitCopyFlash( OperationSlot.ShapeClipboard, operation, CopyFlashTarget.Around( State.Scene.Id, shapes, CanvasView ) );

    /// <summary>Remembers a region of the screen as it shows now, which a capture or a read takes.</summary>
    internal void AwaitRegionFlash( OperationSlot slot, OperationId operation, Rect2 screen ) =>
        AwaitCopyFlash( slot, operation, CopyFlashTarget.Over( State.Scene.Id, DocumentRegion( screen ) ) );

    /// <summary>
    /// Remembers the whole output for a screenshot of it, which the overlay shows; a window's place, or a region the portal lets the user
    /// choose, is not known here, so those do not flash.
    /// </summary>
    internal void AwaitCaptureFlash( CaptureScreen capture )
    {
        if ( capture.Area != LocalNames.WholeOutput )
        {
            AwaitCopyFlash( OperationSlot.Capture, capture.Operation, null );

            return;
        }

        var size = State.Viewport.Size;
        AwaitRegionFlash( OperationSlot.Capture, capture.Operation, new( 0, 0, size.Width, size.Height ) );
    }

    /// <summary>What the finished <paramref name="operation"/> flashes, now forgotten; none for another operation of the slot.</summary>
    private CopyFlashTarget? TakeCopyFlash( OperationSlot slot, OperationId operation )
    {
        if ( !_copyFlashes.Remove( slot, out var pending ) || pending.Operation != operation )
        {
            return null;
        }

        return pending.Target;
    }

    /// <summary>Flashes where the shapes the finished <paramref name="operation"/> copied were.</summary>
    private void FlashCopiedShapes( OperationId operation ) => ShowCopyFlash( TakeCopyFlash( OperationSlot.ShapeClipboard, operation ) );

    /// <summary>Flashes <paramref name="target"/> when a capture's message says its image reached the clipboard and the overlay stays open.</summary>
    internal void FlashCopiedCapture( OperationMessage message, CopyFlashTarget? target )
    {
        if ( message is { Exit: false, Feedback: CopiedRegionNotice or CaptureDeliveredNotice { Copied: true } } )
        {
            ShowCopyFlash( target );
        }
    }

    /// <summary>
    /// Flashes the region Copy text from screen read once text from it is on the clipboard, as its result chip appears when the sweep has
    /// finished its pass.
    /// </summary>
    private void FlashReadText( OperationCompletion<TextRecognized> completion, OperationId operation, TextScanSurface? scan )
    {
        var target = TakeCopyFlash( OperationSlot.TextRecognition, operation );
        if ( completion.TryGetValue( out var read ) && read.Characters > 0 )
        {
            ShowCopyFlash( target, scan?.ResultDelayMs ?? 0 );
        }
    }

    /// <summary>Whether Copy as image reports its picture on the clipboard; its completion is that notice.</summary>
    private static bool IsSelectionImageCopied( OperationCompletion completion ) =>
        completion.Notice is { Feedback: FixedWorkerNotice { Kind: WorkerNoticeId.SelectionImageCopied } };

    /// <summary>Starts the flash around <paramref name="target"/> after <paramref name="delayMs"/>, replacing one already showing.</summary>
    private void ShowCopyFlash( CopyFlashTarget? target, double delayMs = 0 )
    {
        if ( !CanShowCopyFlash( target ) )
        {
            return;
        }

        EndCopyFlash( );
        State.Surfaces.Push( new CopyFlashSurface( CanvasView, target, delayMs ) );
    }

    /// <summary>
    /// Whether a flash around <paramref name="target"/> can show: the setting is on, its page is shown, some of it is on the output, and no
    /// modal surface is open, such as the eyedropper, which reads what the overlay shows.
    /// </summary>
    private bool CanShowCopyFlash( [NotNullWhen( true )] CopyFlashTarget? target ) =>
        target is not null && State.Config.Overlay.CopyFlash && target.Scene == State.Scene.Id && !CanvasView.Modal &&
        target.Outline( State.Viewport, State.Viewport.Size ) is not null;

    /// <summary>Ends the flash at once, as a modal surface opening does.</summary>
    private void EndCopyFlash( ) => State.Surfaces.Remove( CopyFlashSurface.SurfaceId );

    /// <summary>Each tick: a flash that has faded out leaves.</summary>
    private void RetireCopyFlash( )
    {
        if ( State.Surfaces.Find<CopyFlashSurface>( ) is { Expired: true } )
        {
            EndCopyFlash( );
        }
    }

    /// <summary>A region of the screen in document coordinates, as the viewport shows it now.</summary>
    private Rect2 DocumentRegion( Rect2 screen ) => Rect2.FromPoints( State.Viewport.ToScene( new Point2( screen.Left, screen.Top ) ),
        State.Viewport.ToScene( new Point2( screen.Right, screen.Bottom ) ) );
}

file static class LocalNames
{
    /// <summary>The area of a screenshot of the whole output.</summary>
    internal const string WholeOutput = "full";
}
