using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>The progress panel's Cancel button is a press-and-click pair, ended as the other chrome ends theirs.</summary>
public sealed class ProgressSurfaceTests
{
    [Theory]
    [InlineData( "focus" )]
    [InlineData( "leave" )]
    public void ACancelPressThatTheFocusOrThePointerTakesAwayIsNotDrawnPressedAndCancelsNothing( string lost )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ReviewCanvasPng );

        var cancel = CancelButton( s ).Bounds.Center;
        s
            .Move( cancel.X, cancel.Y )
            .Press( cancel.X, cancel.Y );

        Assert.True( Pressed( s ) );

        s.Send( lost == "focus" ? new FocusChanged( 0, true, true, false ) : new PointerLeft( 0 ) );

        Assert.False( Pressed( s ) );

        s.Release( );

        Assert.Single( s.Effects.OfType<StartReviewPreparation>( ) );
        Assert.Empty( s.Effects.OfType<CancelOperation>( ) );
        Assert.NotNull( CancelButton( s ) );
    }

    private static bool Pressed( Scenario s ) => (( WidgetVisual ) CancelButton( s ).Payload).Pressed;

    private static DisplayNode CancelButton( Scenario s ) => s
        .App.Build( )
        .Single( node => node is { Key.Layer: NodeLayer.Overlay, Key.Local: 2, Payload: WidgetVisual { Kind: WidgetKinds.Button, Label: "Cancel" } } );
}
