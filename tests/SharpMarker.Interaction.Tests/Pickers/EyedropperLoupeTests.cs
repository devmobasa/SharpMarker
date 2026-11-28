using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The eyedropper shares the region picker's loupe and places it beside the pointer on any backdrop. The painter shows it only where the
/// overlay's pixel under the pointer is opaque, where the click takes that pixel; LoupeCoverageTests check that with real pixels.
/// </summary>
public sealed class EyedropperLoupeTests
{
    private static DisplayNode? Loupe( Scenario s ) => s
        .App.Build( )
        .SingleOrDefault( node => node.Payload is LoupeVisual );

    private static Scenario OnABoard( )
    {
        var s = Scenario
            .Start( size: new( 1280, 800 ) )
            .Command( CommandNames.ToggleWhiteboard );

        s.App.OpenColorPicker( );
        s.App.BeginEyedropper( );

        return s;
    }

    [Fact]
    public void OnABoardTheLoupeSitsBesideThePointerAndFollowsIt( )
    {
        var s = OnABoard( )
            .Move( 300, 200 );

        var loupe = Loupe( s )!;
        Assert.Equal( (new Point2( 300, 200 ), new Rect2( 318, 218, 418, 342 )), (Assert.IsType<LoupeVisual>( loupe.Payload )
            .Pointer, loupe.Bounds) );

        s.Move( 1270, 790 );
        Assert.Equal( new Rect2( 1152, 648, 1252, 772 ), Loupe( s )!.Bounds );
    }

    /// <summary>Over a frozen desktop and over the live desktop alike the loupe is placed; whether it shows depends on the pixel under it.</summary>
    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void OnAnyBackdropTheLoupeIsPlacedBesideThePointer( bool frozen )
    {
        var s = Scenario.Start( );
        s.App.DirectCapture = true;
        if ( frozen )
        {
            s.Command( CommandNames.ZoomIn );
            s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ),
                new FrozenCaptured( s.Scene.Id, new( new( new string( 'e', 64 ) ), true ), new byte[] { 1 } ) );
        }

        s.App.OpenColorPicker( );
        s.App.BeginEyedropper( );
        s.Move( 200, 150 );

        Assert.Equal( new Rect2( 218, 168, 318, 292 ), Loupe( s )!.Bounds );
    }

    /// <summary>The pick reads what is shown, so the click changes nothing drawn and the loupe stays where it was until the pick completes.</summary>
    [Fact]
    public void TheClickChangesNothingDrawnAndTheLoupeHoldsStillUntilThePickCompletes( )
    {
        var s = OnABoard( )
            .Move( 300, 200 );

        var before = s.App.Build( );

        s.Press( 300, 200 );
        Assert.Equal( before, s.App.Build( ) );

        s.Move( 600, 500 );
        Assert.Equal( new Rect2( 318, 218, 418, 342 ), Loupe( s )!.Bounds );

        s.Complete( Assert.Single( s.Effects.OfType<SampleScreen>( ) ), new Rgba( 1, 2, 3 ) );
        Assert.Null( Loupe( s ) );
    }

    /// <summary>On an output too small to keep the panel off the pointer there is no loupe, since the pick reads the pixel it would cover.</summary>
    [Fact]
    public void NoLoupeCoversThePointer( )
    {
        var s = Scenario
            .Start( size: new( 120, 100 ) )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.EnterPenMode )
            .Command( CommandNames.PickScreenColor )
            .Move( 60, 50 );

        Assert.Contains( TestSurfaceNames.Eyedropper, s.Surfaces );
        Assert.Null( Loupe( s ) );
    }
}
