using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The eyedropper picks the colour shown at the click, its own hint included, so the hint keeps out of the pointer's way, and the click
/// itself changes nothing that is drawn.
/// </summary>
public sealed class EyedropperHintTests
{
    /// <summary>The hint's node is the strip it paints, so the loupe moving above it repaints only the loupe.</summary>
    [Fact]
    public void TheHintMovesToTheTopWhileThePointerIsInTheBottomQuarter( )
    {
        var s = Scenario.Start( size: new( 1280, 800 ) );
        s.App.OpenColorPicker( );
        s.App.BeginEyedropper( );
        Assert.Equal( new Rect2( 340, 730, 940, 766 ), Hint( s )
            .Bounds );

        s.Move( 640, 700 );
        Assert.Equal( new Rect2( 340, 34, 940, 70 ), Hint( s )
            .Bounds );

        s.Move( 640, 300 );
        Assert.Equal( new Rect2( 340, 730, 940, 766 ), Hint( s )
            .Bounds );
    }

    [Fact]
    public void TheClickThatPicksChangesNothingDrawn( )
    {
        var s = Scenario.Start( size: new( 1280, 800 ) );
        s.App.OpenColorPicker( );
        s.App.BeginEyedropper( );
        s.Move( 640, 700 );
        var before = s.App.Build( );

        s.Press( 640, 700 );

        Assert.Single( s.Effects.OfType<SampleScreen>( ) );
        Assert.Equal( before, s.App.Build( ) );
    }

    /// <summary>The read may arrive frames later; moving the pointer meanwhile must not bring the hint over the point being read.</summary>
    [Fact]
    public void AfterTheClickTheHintHoldsStillUntilThePickCompletes( )
    {
        var s = Scenario.Start( size: new( 1280, 800 ) );
        s.App.OpenColorPicker( );
        s.App.BeginEyedropper( );
        s.Move( 640, 700 );
        s.Press( 640, 700 );

        s.Move( 640, 300 );

        Assert.Equal( 70, Hint( s )
            .Bounds.Bottom );
    }

    private static DisplayNode Hint( Scenario s ) => s
        .App.Build( )
        .Single( node => node.Key.Owner == "eyedropper" );
}
