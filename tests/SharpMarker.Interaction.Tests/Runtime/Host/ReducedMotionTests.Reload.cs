using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class ReducedMotionTests
{
    [Fact]
    public void AScanResultPendingAfterAReloadKeepsItsWake( )
    {
        var s = StartScan( );
        s.App.ApplyConfiguration( s.App.State.Config with { Overlay = s.App.State.Config.Overlay with { CopyFlash = false } } );
        s.Advance( 200 );
        s.Complete( Assert.Single( s.Effects.OfType<RecognizeText>( ) ), new TextRecognized( 12, false ) );
        s.App.ApplyConfiguration( Reduced( s.App.State.Config ) );
        s.Advance( 16 );

        Assert.True( Assert.Single( s.App.Build( ).Select( node => node.Payload ).OfType<TextScanVisual>( ) ).Still );
        Assert.Equal( TimeSpan.FromMilliseconds( 984 ), s.App.NextDelay( ) );
        s.Wait( 983 );
        Assert.Equal( TimeSpan.FromMilliseconds( 1 ), s.App.NextDelay( ) );
        s.Advance( 1 );
        Assert.Equal( 1, Chip( s, "text-scan" ).Opacity );
        Assert.Equal( TimeSpan.FromMilliseconds( 4500 ), s.App.NextDelay( ) );
    }

    [Fact]
    public void AToolbarFadeSnappedMidwayNeverResumes( )
    {
        var s = Scenario
            .Start( size: Output )
            .Move( 900, 600 )
            .Advance( 4000 )
            .Advance( 50 );

        Assert.InRange( ToolbarOpacity( s ), 0.56f, 0.99f );

        s.App.ApplyConfiguration( Reduced( s.App.State.Config ) );
        s.Advance( 0 );
        Assert.Equal( 0.55f, ToolbarOpacity( s ) );
        Assert.Null( s.App.NextDelay( ) );

        RestoreMotion( s );
        Assert.Equal( 0.55f, ToolbarOpacity( s ) );
        s.Advance( 30 );
        Assert.Equal( 0.55f, ToolbarOpacity( s ) );
        Assert.Null( s.App.NextDelay( ) );
    }

    [Fact]
    public void ADodgeSnappedMidwayNeverResumes( )
    {
        var time = new ManualTimeProvider( );
        var clock = new InteractionClock( time );
        var dodge = new ChromeDodge( clock );
        var resting = new Rect2( 100, 8, 500, 56 );
        var contact = new DodgeContact( new( 300, 70 ), 43 );
        dodge.Update( clock.Timestamp, resting, Output, contact );
        time.Advance( TimeSpan.FromMilliseconds( 30 ) );
        dodge.Tick( clock.Timestamp, resting, Output, contact );
        Assert.InRange( dodge.Offset.Y, -28, -1 );

        dodge.Reduced = true;
        dodge.Tick( clock.Timestamp, resting, Output, contact );
        Assert.Equal( new Vector2( 0, -29 ), dodge.Offset );
        Assert.Null( dodge.NextDeadline );

        dodge.Reduced = false;
        dodge.Update( clock.Timestamp, resting, Output, contact );
        Assert.Equal( new Vector2( 0, -29 ), dodge.Offset );
        Assert.Null( dodge.NextDeadline );

        dodge.Update( clock.Timestamp, resting, Output, null );
        Assert.NotNull( dodge.NextDeadline );
        time.Advance( TimeSpan.FromMilliseconds( 600 ) );
        dodge.Tick( clock.Timestamp, resting, Output, null );
        time.Advance( TimeSpan.FromMilliseconds( 220 ) );
        dodge.Tick( clock.Timestamp, resting, Output, null );
        Assert.Equal( default, dodge.Offset );
        Assert.Null( dodge.NextDeadline );
    }

    [Fact]
    public void APaletteLandingSnappedMidwayNeverResumes( )
    {
        var s = Scenario
            .Start( Scenario.StillToolbar( ), size: Output )
            .Command( CommandNames.OpenCommandPalette )
            .Advance( 32 );

        Assert.Contains( s.App.Build( ), node => node.Payload is ThrustersVisual );

        s.App.ApplyConfiguration( Reduced( s.App.State.Config ) );
        var resting = Query( s ).Bounds;
        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is ThrustersVisual );
        s.Advance( 0 );
        Assert.Null( s.App.NextDelay( ) );

        RestoreMotion( s );
        Assert.Equal( resting, Query( s ).Bounds );
        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is ThrustersVisual );
        Assert.Null( s.App.NextDelay( ) );
    }

    [Fact]
    public void APeekSlideSnappedBeforeItsNextFrameNeverResumes( )
    {
        var s = Scenario
            .Start( Scenario.StillToolbar( ) )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.ReturnToTransparent )
            .Key( TestKeys.F3 )
            .Advance( 250 )
            .Advance( 32 );

        Assert.True( PeekTop( s ) < 8 );

        s.App.ApplyConfiguration( Reduced( s.App.State.Config ) );
        Assert.Equal( 8, PeekTop( s ) );
        s.Advance( 0 );
        Assert.Null( s.App.NextDelay( ) );

        RestoreMotion( s );
        Assert.Equal( 8, PeekTop( s ) );
        Assert.Null( s.App.NextDelay( ) );
    }

    [Fact]
    public void ARecognitionFadeSnappedMidwayNeverResumes( )
    {
        var s = DrawCircle( Scenario
                .Start( Scenario.StillToolbar( ) )
                .Key( TestKeys.S ) )
            .Release( )
            .Advance( 1200 );

        Assert.InRange( Chip( s, "recognition-chip" ).Opacity, 0.1f, 0.9f );

        s.App.ApplyConfiguration( Reduced( s.App.State.Config ) );
        Assert.Equal( 1, Chip( s, "recognition-chip" ).Opacity );
        s.Advance( 0 );
        Assert.Equal( TimeSpan.FromMilliseconds( 300 ), s.App.NextDelay( ) );

        RestoreMotion( s );
        Assert.Equal( 1, Chip( s, "recognition-chip" ).Opacity );
        s.Advance( 299 );
        Assert.Equal( 1, Chip( s, "recognition-chip" ).Opacity );
        s.Advance( 1 );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "recognition-chip" );
    }

    [Fact]
    public void ATextResultFadeSnappedMidwayNeverResumes( )
    {
        var s = StartScan( );
        s.Advance( 200 );
        s.Complete( Assert.Single( s.Effects.OfType<RecognizeText>( ) ), new TextRecognized( 12, false ) );
        s.Advance( 5200 );
        Assert.InRange( Chip( s, "text-scan" ).Opacity, 0.1f, 0.9f );

        s.App.ApplyConfiguration( Reduced( s.App.State.Config ) );
        Assert.Equal( 1, Chip( s, "text-scan" ).Opacity );
        s.Advance( 0 );
        Assert.Equal( TimeSpan.FromMilliseconds( 300 ), s.App.NextDelay( ) );

        RestoreMotion( s );
        Assert.Equal( 1, Chip( s, "text-scan" ).Opacity );
        s.Advance( 300 );
        Assert.DoesNotContain( "text-scan", s.Surfaces );
    }

    private static void RestoreMotion( Scenario s ) =>
        s.App.ApplyConfiguration( s.App.State.Config with { Ui = s.App.State.Config.Ui with { ReducedMotion = ReducedMotion.Off } } );

    private static float PeekTop( Scenario s ) => s
        .App.Build( )
        .Single( node => node.Key.Owner == "peek:strip" ).Bounds.Top;

    private static Scenario StartScan( )
    {
        var s = Scenario
            .Start( Scenario.StillToolbar( ) )
            .Key( TestKeys.CtrlShiftX );

        var pixels = new AssetId( new string( 'd', 64 ) );
        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ),
            new FrozenCaptured( s.Scene.Id, new( pixels, true ), new byte[] { 1 } ) );

        return s
            .Press( 100, 100 )
            .Move( 300, 140 )
            .Release( );
    }
}
