using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>When the strip shows, how long a press counts as a tap, and the wait that boards.peekDelayMs sets.</summary>
public sealed partial class BoardPeekTests
{
    /// <summary>The strip begins before a press stops being a tap, so a slow tap may show a part of it and still opens the panel.</summary>
    [Fact]
    public void ASlowTapOpensThePanelAlsoWhenTheStripHasBegunToShow( )
    {
        var s = TwoWhiteboardPages( );
        var shown = s.Scene.Id;

        s
            .Key( TestKeys.F3 )
            .Advance( 160 )
            .Advance( 80 );

        Assert.Single( Nodes( s, "peek:strip" ) );
        s.Key( TestKeys.F3, pressed: false );

        Assert.Equal( shown, s.Scene.Id );
        Assert.Contains( TestSurfaceNames.Boards, s.Surfaces );
        Assert.DoesNotContain( TestSurfaceNames.Peek, s.Surfaces );
    }

    /// <summary>A card chosen on the strip says that the press is no tap, however soon the key is let go.</summary>
    [Fact]
    public void ACardChosenSoonIsShownAndDoesNotOpenThePanel( )
    {
        var s = TwoWhiteboardPages( );

        s
            .Key( TestKeys.F3 )
            .Advance( 160 )
            .Key( TestKeys.Right )
            .Advance( 40 )
            .Key( TestKeys.F3, pressed: false );

        Assert.Equal( BoardId.Whiteboard, s.Scene.Board );
        Assert.DoesNotContain( TestSurfaceNames.Boards, s.Surfaces );
        Assert.DoesNotContain( TestSurfaceNames.Peek, s.Surfaces );
    }

    /// <summary>Holding the key answers soon: the strip is at rest 270 ms after the press, and each frame of its slide is due within 8 ms.</summary>
    [Fact]
    public void TheStripIsAtRestSoonAfterThePress( )
    {
        var s = TwoWhiteboardPages( );
        s
            .Key( TestKeys.F3 )
            .Advance( 150 );

        for ( var elapsed = 0; elapsed < 120; elapsed += 8 )
        {
            Assert.True( s.App.NextDelay( ) <= TimeSpan.FromMilliseconds( 8 ) );
            s.Advance( 8 );
        }

        Assert.Equal( 8, Nodes( s, "peek:strip" )
            .Single( )
            .Bounds.Top );

        Assert.Null( s.App.NextDelay( ) );
    }

    /// <summary>With a longer wait, a key let go before the strip begins is a tap, however long it was held.</summary>
    [Fact]
    public void ALongerWaitShowsTheStripLaterAndMakesALongerPressATap( )
    {
        var s = WithPeekDelay( 400 );

        s
            .Key( TestKeys.F3 )
            .Advance( 390 );

        Assert.Empty( Nodes( s, "peek:strip" ) );
        s.Key( TestKeys.F3, pressed: false );
        Assert.Contains( TestSurfaceNames.Boards, s.Surfaces );

        var held = WithPeekDelay( 400 );
        held
            .Key( TestKeys.F3 )
            .Advance( 410 );

        Assert.Single( Nodes( held, "peek:strip" ) );
        held.Key( TestKeys.F3, pressed: false );
        Assert.DoesNotContain( TestSurfaceNames.Boards, held.Surfaces );
        Assert.DoesNotContain( TestSurfaceNames.Peek, held.Surfaces );
    }

    /// <summary>Without a wait the strip begins with the press, and a tap still opens the panel.</summary>
    [Fact]
    public void WithoutAWaitTheStripBeginsAtOnceAndATapStillOpensThePanel( )
    {
        var s = WithPeekDelay( 0 );

        s
            .Key( TestKeys.F3 )
            .Advance( 1 );

        Assert.Single( Nodes( s, "peek:strip" ) );
        s
            .Advance( 200 )
            .Key( TestKeys.F3, pressed: false );

        Assert.Contains( TestSurfaceNames.Boards, s.Surfaces );
        Assert.DoesNotContain( TestSurfaceNames.Peek, s.Surfaces );
    }

    [Fact]
    public void AReloadChangesTheWait( )
    {
        var s = TwoWhiteboardPages( );
        var config = s.App.State.Config;

        s.App.ApplyConfiguration( config with { Boards = config.Boards with { PeekDelayMs = 50 } } );
        s
            .Key( TestKeys.F3 )
            .Advance( 60 );

        Assert.Single( Nodes( s, "peek:strip" ) );
    }

    private static Scenario WithPeekDelay( int milliseconds ) =>
        Scenario.Start( Scenario.StillToolbar( ) with { Boards = new( ) { PeekDelayMs = milliseconds } } );
}
