using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class CaptureRoutingTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void DeliveryCancelHitTestingDoesNotDependOnAPaintIncludingAfterResize( bool resized )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.CaptureFileFull );

        var request = Assert.Single( s.Effects.OfType<CaptureScreen>( ) );
        s.Send( new AcquisitionFinished( 0, request.Operation ) );
        if ( resized )
        {
            s.App.ResizeViewport( new( 1000, 700 ) );
        }

        var size = s.App.State.Viewport.Size;
        s
            .Press( size.Width - 40, size.Height - 16 )
            .Release( );

        Assert.Contains( s.Effects, effect => effect is CancelOperation { Operation: var id } && id == request.Operation );
        Assert.Empty( s.Scene.Shapes );
    }

    [Fact]
    public void FocusLossCancelsTheChipPressWithoutCancelingScreenshotDelivery( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.CaptureFileFull );

        var request = Assert.Single( s.Effects.OfType<CaptureScreen>( ) );
        s.Send( new AcquisitionFinished( 0, request.Operation ) );
        s.App.Build( );
        s
            .Press( 760, 584 )
            .Send( new FocusChanged( 0, Keyboard: true, Pointer: true, Gained: false ) )
            .Release( );

        Assert.DoesNotContain( s.Effects, effect => effect is CancelOperation );
        Assert.True( s.App.State.Operations.IsBusy( OperationSlot.Capture ) );
    }

    [Fact]
    public void SavingScreenshotKeepsDrawingAvailableAndHasAnExplicitCancelChip( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.CaptureFileFull );

        var request = Assert.Single( s.Effects.OfType<CaptureScreen>( ) );
        s.Send( new AcquisitionFinished( 0, request.Operation ) );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Saving screenshot…" } );
        s
            .Press( 300, 300 )
            .Move( 340, 340 )
            .Release( );

        Assert.Single( s.Scene.Shapes );
        Assert.True( s.App.State.Operations.IsBusy( OperationSlot.Capture ) );
        var chip = s
            .App.Build( )
            .Single( node => node.Payload is WidgetVisual { Label: "Cancel", Kind: WidgetKind.ActionButton } );

        s
            .Press( chip.Bounds.Center.X, chip.Bounds.Center.Y )
            .Release( );

        Assert.Contains( s.Effects, effect => effect is CancelOperation { Operation: var id } && id == request.Operation );
        Assert.Contains( request.Operation, s.App.State.Operations.CancelRequests( OperationSlot.Capture ) );
        s.Complete( request, new OperationFailure( "Canceled" ) );
        Assert.False( s.App.State.Operations.IsBusy( OperationSlot.Capture ) );
    }

    [Fact]
    public void AStaleAcquisitionCannotRemoveTheCurrentModalCapture( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.CaptureFileFull );

        var first = Assert.Single( s.Effects.OfType<CaptureScreen>( ) );
        s
            .Key( TestKeys.Escape )
            .Complete( first, new OperationFailure( "Canceled" ) )
            .Command( CommandNames.CaptureFileFull );

        s.Send( new AcquisitionFinished( 0, first.Operation ) );
        s
            .Press( 300, 300 )
            .Move( 340, 340 )
            .Release( );

        Assert.Empty( s.Scene.Shapes );
        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Saving screenshot…" } );
    }

    [Fact]
    public void EscapeCancelsAnActiveCaptureInsteadOfExitingOrEditingTheScene( )
    {
        var scenario = Scenario.Start( );
        scenario.Command( CommandNames.CaptureFileFull );
        scenario.Key( TestKeys.Escape );
        Assert.Contains( scenario.Effects, effect => effect is CancelOperation );
        Assert.DoesNotContain( scenario.Effects, effect => effect is Exit );
    }
}
