using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Interaction.Capture;

internal sealed class ReviewContext( InteractionRuntime owner )
{
    internal UiText UiText => owner.UiText;

    internal string? FileActionRefusal => owner.Onboarding.FileActionRefusal;

    internal Size2 Size => owner.State.Viewport.Size;

    internal Outcome? OutputShortcut( KeyEvent key )
    {
        var move = owner.Commands.Owners( key ).Any( command => command.Name is CommandNames.FocusNextOutput or CommandNames.FocusPrevOutput );

        return move ? owner.HandleForwardedShortcut( key ) : null;
    }

    internal bool Pending( OperationId operation ) => owner.State.Operations.TrySlot( operation, out var slot ) &&
                                                      slot is OperationSlot.ReviewDelivery or OperationSlot.ShapeClipboard;

    internal void Close( ) => owner.State.Surfaces.Remove( new( SurfaceNames.Review ) );

    internal bool CutsPending( OperationId operation ) => owner.State.Operations.TrySlot( operation, out var slot ) && slot == OperationSlot.ReviewCut;

    internal Outcome CancelCuts( )
    {
        var canceled = owner.State.Operations.Cancel( OperationSlot.ReviewCut );

        return new( true, [.. canceled.Select( id => new CancelOperation( id ) )] );
    }

    internal (OperationId Id, Outcome Outcome) PrepareCuts( ReviewImage image, PixelCrop crop, ImmutableArray<ReviewCut> cuts )
    {
        var canceled = CancelCuts( );
        var admission = owner.State.Operations.Admit( OperationSlot.ReviewCut, owner.UiText.Operations );

        return (admission.Id, canceled.Combine( Outcome.With( new PrepareReviewCuts( admission.Id, image, crop, cuts ) ) ));
    }

    internal Outcome Cancel( OperationId operation ) => owner.State.Operations.TrySlot( operation, out var slot ) ? owner.CancelSlot( slot ) : Outcome.Consumed;

    /// <summary>Closes the card after a delivery, flashing <paramref name="copied"/> where it was on the page when it reached the clipboard.</summary>
    internal void Finished( OperationMessage message, CopyFlashTarget copied )
    {
        Close( );
        owner.FlashCopiedCapture( message, copied );
        if ( message.SavedPath is { } path )
        {
            owner.Results.Saved( path, message );

            return;
        }

        owner.State.Notices.Tell( message.Describe( UiText ) );
    }

    internal (OperationId? Id, Outcome Outcome) Deliver( ReviewImage image, PixelCrop crop, bool clipboard, string? sink, bool? screenshotDrawings )
    {
        var admission = owner.State.Operations.Admit( OperationSlot.ReviewDelivery, owner.UiText.Operations );

        if ( !admission.Accepted )
        {
            return (null, Outcome.Consumed);
        }

        var delivery = new DeliverReview( admission.Id, image.Png, crop, clipboard ) { Sink = sink, ScreenshotDrawings = screenshotDrawings };

        return (admission.Id, Outcome.With( delivery ));
    }

    internal (OperationId? Id, Outcome Outcome) Board( ReviewImage image, RegionReviewImage region, PixelCrop crop, Rect2? outputBounds = null )
    {
        if ( !owner.Publisher.AdmitNewShapes( 1 ) )
        {
            return (null, Outcome.Consumed);
        }

        var admission = owner.State.Operations.Admit( OperationSlot.ShapeClipboard, owner.UiText.Operations );
        if ( !admission.Accepted )
        {
            owner.State.Notices.Tell( admission.Refusal ?? owner.UiText.Operations.Finish );

            return (null, Outcome.Consumed);
        }

        var bounds = ReviewGeometry.PageCrop( region.Bounds, image.Width, image.Height, crop );

        return (admission.Id, Outcome.With( new InsertReviewedRegion( admission.Id, image.Png, crop, region.Scene, outputBounds ?? bounds ) ));
    }
}
