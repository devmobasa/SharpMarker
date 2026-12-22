using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class AcquisitionDeadlineTests
{
    [Fact]
    public void PortalZoomWaitsForConsentThenRestoresItsProcessingDeadline( )
    {
        var scenario = Scenario
            .Start( )
            .Command( CommandNames.ZoomIn );
        var capture = Assert.Single( scenario.Effects.OfType<CaptureBackground>( ) );
        var operations = scenario.App.State.Operations;
        Assert.Equal( scenario.App.State.Clock.After( TimeSpan.FromSeconds( 4 ) ), operations.NextDeadline );
        scenario.Advance( 3_000 );
        Assert.True( operations.IsBusy( OperationSlot.ZoomFreeze ) );

        operations.WaitForChoice( capture.Operation );
        scenario.Advance( 3_600_000 );
        Assert.True( operations.IsBusy( OperationSlot.ZoomFreeze ) );
        Assert.True( operations.TryFinishChoosing( capture.Operation, out var slot ) );
        Assert.Equal( OperationSlot.ZoomFreeze, slot );
        scenario.Advance( 3_999 );
        Assert.True( operations.IsBusy( slot ) );

        Assert.True( operations.TryFinishChoosing( capture.Operation, out _ ) );
        scenario.Advance( 1 );
        Assert.False( operations.IsBusy( slot ) );
        Assert.Contains( scenario.Effects, effect => effect is CancelOperation cancel && cancel.Operation == capture.Operation );
        Assert.False( operations.TryFinishChoosing( capture.Operation, out _ ) );
    }

    [Fact]
    public void ThePortalsColourPickerWaitsForThePerson( )
    {
        var scenario = Scenario
            .Start( )
            .Command( CommandNames.PickScreenColor );
        var operations = scenario.App.State.Operations;
        var pick = Assert.NotNull( operations.LiveIn( OperationSlot.ColorSample ) );
        Assert.Equal( scenario.App.State.Clock.After( TimeSpan.FromSeconds( 30 ) ), operations.NextDeadline );

        operations.WaitForChoice( pick );
        scenario.Advance( 3_600_000 );

        Assert.True( operations.IsBusy( OperationSlot.ColorSample ) );
        Assert.Contains( TestSurfaceNames.Eyedropper, scenario.Surfaces );
    }

    [Theory]
    [InlineData( OperationSlot.Import, 10 )]
    [InlineData( OperationSlot.PdfImport, 300 )]
    [InlineData( OperationSlot.SessionFile, 30 )]
    [InlineData( OperationSlot.RecordingStart, 900 )]
    public void ProcessingAfterAChoiceHasItsOwnDeadline( OperationSlot slot, int seconds )
    {
        var scenario = Scenario.Start( );
        var operations = scenario.App.State.Operations;
        var request = operations.Admit( slot, scenario.App.UiText.Operations, choosing: true );
        scenario.Advance( 3_600_000 );
        Assert.True( operations.IsHeld( OperationHold.Overlay ) );

        scenario.Send( new AcquisitionFinished( scenario.App.State.Clock.Timestamp, request.Id ) );
        scenario.Advance( (seconds - 1) * 1000 );
        Assert.True( operations.IsHeld( OperationHold.Overlay ) );

        // A duplicate boundary must not renew the processing budget.
        scenario.Send( new AcquisitionFinished( scenario.App.State.Clock.Timestamp, request.Id ) );
        scenario.Advance( 1000 );

        Assert.False( operations.IsHeld( OperationHold.Overlay ) );
        Assert.Contains( scenario.Effects, effect => effect is CancelOperation cancel && cancel.Operation == request.Id );
        Assert.False( operations.Complete( request.Id, out _ ) );
    }
}
