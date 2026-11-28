using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ReviewRoutingTests
{
    [Fact]
    public void AReviewDeadlineAllowsRetryAndRejectsItsStaleOutcome( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ReviewCanvasPng );

        var preparation = s
            .Effects.OfType<StartReviewPreparation>( )
            .Single( );

        s.Complete( preparation, new ReviewImage( new byte[] { 1 }, new byte[] { 2 }, 400, 300, new DiagnosticWorkerNotice( "Canvas" ) ) );
        s.Key( TestKeys.CtrlC );
        var first = s
            .Effects.OfType<DeliverReview>( )
            .Single( );

        s.Advance( 30001 );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "review:status" && node.Payload is WidgetVisual { Label: "Timed out; retry Copy or Save" } );
        s.Key( TestKeys.CtrlC );
        var retry = s
            .Effects.OfType<DeliverReview>( )
            .Last( );

        Assert.NotEqual( first.Operation, retry.Operation );
        s.Send( new Completed( 0, first.Operation, OperationCompletion.Of( new OperationMessage( "Stale success" ) ) ) );
        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Stale success" } );
        s.Send( new Completed( 0, retry.Operation, OperationCompletion.Of( new OperationMessage( "Copied 400 × 300" ) ) ) );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Copied 400 × 300" } );
    }

    [Fact]
    public void ReadyReviewBlocksCanvasShortcutsAndOwnsCropDeliveryAndCancel( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ReviewCanvasPng );

        var preparation = s
            .Effects.OfType<StartReviewPreparation>( )
            .Single( );

        s.Complete( preparation, new ReviewImage( new byte[] { 1 }, new byte[] { 2 }, 400, 300, new DiagnosticWorkerNotice( "Canvas" ) ) );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "review:image" );
        s.Effects.Clear( );
        s
            .Key( TestKeys.Delete )
            .Key( "E" )
            .Key( TestKeys.CtrlQ )
            .Key( TestKeys.CtrlK );

        Assert.DoesNotContain( s.Effects, effect => effect is Exit );
        Assert.DoesNotContain( TestSurfaceNames.Palette, s.Surfaces );
        s
            .Key( TestKeys.CtrlAltRight )
            .Key( TestKeys.CtrlS );

        var delivery = Assert.Single( s.Effects.OfType<DeliverReview>( ) );
        Assert.Equal( new PixelCrop( 1, 0, 400, 300 ), delivery.Crop );
        Assert.False( delivery.Clipboard );
        s.Key( TestKeys.Escape );
        Assert.Contains( s.Effects, effect => effect is CancelOperation cancel && cancel.Operation == delivery.Operation );
        Assert.Contains( TestSurfaceNames.Review, s.Surfaces );
        s.Send( new Completed( 0, delivery.Operation, delivery.Fail( "Canceled" ) ) );
        s.Key( TestKeys.Escape );
        Assert.DoesNotContain( TestSurfaceNames.Review, s.Surfaces );
    }
}
