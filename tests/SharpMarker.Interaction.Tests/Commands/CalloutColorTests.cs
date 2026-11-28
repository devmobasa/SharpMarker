using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// A callout's colour is its badge, as Wayscriber's numbered markers have one colour. A placed callout is not selected, so a colour
/// picked next sets the next callout's badge and ring rather than recolouring the last one.
/// </summary>
public sealed class CalloutColorTests
{
    private static readonly Rgba Red = DrawingColors.Named( "red" );

    private static readonly Rgba Blue = DrawingColors.Named( "blue" );

    [Fact]
    public void APlacedCalloutIsNotSelectedSoASwatchColoursTheNextCalloutsBadgeAndRing( )
    {
        var s = Scenario
            .Start( size: new( 1920, 1080 ) )
            .Command( CommandNames.EnterCalloutMode )
            .Press( 300, 300 )
            .Release( );

        Assert.Empty( s.App.State.Selection );

        Swatch( s, 2 )
            .Press( 500, 300 )
            .Release( );

        var callouts = s
            .Scene.Shapes.OfType<CalloutShape>( )
            .ToArray( );

        Assert.Equal( (Red, Red), (callouts[0].Style.Stroke, callouts[0].Style.Fill) );
        Assert.Equal( (Blue, Blue), (callouts[1].Style.Stroke, callouts[1].Style.Fill) );
    }

    [Fact]
    public void RecolouringASelectedCalloutSetsItsBadgeToo( )
    {
        var s = Scenario
            .Start( size: new( 1920, 1080 ) )
            .Command( CommandNames.EnterCalloutMode )
            .Press( 300, 300 )
            .Release( )
            .Command( CommandNames.EnterSelectMode )
            .Press( 300, 300 )
            .Release( );

        Assert.Single( s.App.State.Selection );

        Swatch( s, 2 );

        var callout = Assert.IsType<CalloutShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( (Blue, Blue), (callout.Style.Stroke, callout.Style.Fill) );
    }

    private static Scenario Swatch( Scenario s, int index )
    {
        var swatch = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:swatch:" + index ).Bounds.Center;

        return s
            .Press( swatch.X, swatch.Y )
            .Release( );
    }
}
