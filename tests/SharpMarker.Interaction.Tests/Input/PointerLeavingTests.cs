using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Nothing points at the canvas once the pointer leaves it, as when a finger lifts with no mouse over the overlay: the pixel eraser's
/// outline, the laser and the spotlight drawn where it was go with it, and the leave asks for the frame that shows it.
/// </summary>
public sealed class PointerLeavingTests
{
    [Fact]
    public void ThePixelEraserOutlineGoesWithThePointer( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterObjectEraserMode )
            .Command( CommandNames.EraserModePixel )
            .Move( 300, 300 );

        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "eraser-brush" );

        Assert.True( s.App.Handle( new PointerLeft( 0 ) )
            .Handled );

        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "eraser-brush" );
    }

    [Theory]
    [InlineData( CommandNames.ToggleLaserPointer )]
    [InlineData( CommandNames.ToggleSpotlight )]
    public void TheLaserAndTheSpotlightGoWithThePointer( string mode )
    {
        var s = Scenario
            .Start( )
            .Command( mode )
            .Move( 300, 300 );

        Assert.Single( s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<PresentationVisual>( ) );

        Assert.True( s.App.Handle( new PointerLeft( 0 ) )
            .Handled );

        Assert.Empty( s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<PresentationVisual>( ) );
    }

    /// <summary>Moving onto the toolbar is no loss: the laser and the spotlight stay where they were, as over any chrome.</summary>
    [Theory]
    [InlineData( CommandNames.ToggleLaserPointer )]
    [InlineData( CommandNames.ToggleSpotlight )]
    public void MovingOntoTheToolbarKeepsTheLaserAndTheSpotlight( string mode )
    {
        var s = Scenario
            .Start( )
            .Command( mode )
            .Move( 300, 300 );

        var toolbar = Toolbar( s );

        s.Move( toolbar.X, toolbar.Y );

        // The laser stroke's ink stays as well and fades on its own; the pointer's effect is the one that must not go.
        Assert.Single( s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<PresentationVisual>( ), visual => visual.Kind != PresentationKind.LaserInk );
    }

    /// <summary>A press canceled with a pointer still over the overlay, as a touch canceled with the mouse over the toolbar, keeps them.</summary>
    [Theory]
    [InlineData( CommandNames.ToggleLaserPointer )]
    [InlineData( CommandNames.ToggleSpotlight )]
    public void ACanceledPressKeepsTheLaserAndTheSpotlight( string mode )
    {
        var s = Scenario
            .Start( )
            .Command( mode )
            .Move( 300, 300 )
            .Press( 300, 300 )
            .Move( 340, 320 );

        s
            .Send( new PointerCanceled( 0 ) )
            .Move( Toolbar( s )
                .X, Toolbar( s )
                .Y );

        // The laser stroke's ink stays as well and fades on its own; the pointer's effect is the one that must not go.
        Assert.Single( s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<PresentationVisual>( ), visual => visual.Kind != PresentationKind.LaserInk );
    }

    /// <summary>A canceled press abandons its stroke: the release that follows finds none to finish.</summary>
    [Fact]
    public void ACanceledPressAbandonsItsStroke( )
    {
        var s = Scenario
            .Start( )
            .Press( 300, 300 )
            .Move( 340, 320 );

        s
            .Send( new PointerCanceled( 0 ) )
            .Move( 380, 360 )
            .Release( );

        Assert.Empty( s.Scene.Shapes );
    }

    /// <summary>A press on a chrome button ended by the pointer going, as a canceled touch with no mouse, asks for the frame that lifts it.</summary>
    [Fact]
    public void APressedButtonLiftsWhenThePointerGoes( )
    {
        var s = Scenario.Start( size: new( 1280, 800 ) );
        var zoom = s
            .App.Build( )
            .Single( node => node.Key.Owner == "zoom-pill:in" ).Bounds.Center;

        s.Press( zoom.X, zoom.Y );
        Assert.True( Pressed( s ) );

        Assert.True( s.App.Handle( new PointerLeft( 0 ) )
            .Handled );

        Assert.False( Pressed( s ) );
    }

    private static bool Pressed( Scenario s ) =>
        Assert.IsType<WidgetVisual>( s
                .App.Build( )
                .Single( node => node.Key.Owner == "zoom-pill:in" )
                .Payload ).Pressed;

    private static Point2 Toolbar( Scenario s ) => s
        .App.Build( )
        .First( node => node.Key.Owner.StartsWith( "toolbar:", StringComparison.Ordinal ) &&
                        node.Payload is WidgetVisual { Kind: WidgetKind.Button or WidgetKind.Toggle } )
        .Bounds.Center;
}
