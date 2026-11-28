using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Wayscriber's region picker switches: the size readout and the key legend, on by default, and the pixel loupe while dragging, off by
/// default. They are read as each frame is built, so a reload applies them to a picker already open.
/// </summary>
public sealed class RegionPickerSwitchTests
{
    private static readonly AssetId Pixels = new( new string( 'e', 64 ) );

    private static Scenario Picking( CaptureConfig? capture = null )
    {
        var s = Scenario.Start( new( ) { Capture = capture ?? new( ) { RegionReview = false } } );
        s.App.DirectCapture = true;
        s
            .Move( 123.6f, 45.2f )
            .Command( CommandNames.CaptureSelection );

        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ), new FrozenCaptured( s.Scene.Id, new( Pixels, true ), new byte[] { 1 } ) );

        return s;
    }

    private static ScreenRegionVisual Visual( Scenario s ) => ( ScreenRegionVisual ) s
        .App.Build( )
        .Single( node => node.Key.Owner == TestNodeNames.RegionPicker ).Payload;

    private static DisplayNode? Loupe( Scenario s ) => s
        .App.Build( )
        .SingleOrDefault( node => node.Payload is LoupeVisual );

    [Fact]
    public void TheSwitchesDefaultAsWayscribersDo( )
    {
        var capture = new CaptureConfig( );

        Assert.Equal( (true, true, false), (capture.ShowRegionSizeReadout, capture.ShowRegionLegend, capture.ShowRegionLoupe) );
    }

    /// <summary>Before a drag the chip gives the pointer's position, in the coordinates the region is cropped in; then the region's size.</summary>
    [Fact]
    public void TheReadoutGivesThePointersPositionThenTheDraggedSize( )
    {
        var s = Picking( );

        // The chip sits below and right of the pointer, as before.
        var idle = Visual( s );
        Assert.Equal( "123, 45", idle.Size );
        Assert.Equal( new Point2( 123.6f + 16, 45.2f + 16 ), new Point2( idle.SizeBounds!.Value.Left, idle.SizeBounds.Value.Top ) );

        s
            .Press( 100, 100 )
            .Move( 260, 190 );

        Assert.Equal( "160 × 90", Visual( s )
            .Size );
    }

    [Fact]
    public void TheLegendShowsUntilTheFirstDragAndNotAfterIt( )
    {
        var s = Picking( );
        Assert.NotNull( Visual( s )
            .Legend );

        s
            .Press( 300, 300 )
            .Move( 302, 301 )
            .Release( );

        Assert.Contains( TestSurfaceNames.RegionPicker, s.Surfaces );
        Assert.Null( Visual( s )
            .Legend );
    }

    /// <summary>A reload turns the readout and the legend off and on in the picker already open; the waiting notice is not the legend.</summary>
    [Fact]
    public void AReloadAppliesTheReadoutAndLegendSwitchesToAnOpenPicker( )
    {
        var s = Picking( );
        var hidden = new AppConfig { Capture = new( ) { RegionReview = false, ShowRegionSizeReadout = false, ShowRegionLegend = false } };

        s.App.ApplyConfiguration( hidden );
        var bare = Visual( s );
        Assert.Null( bare.Legend );
        Assert.Null( bare.Size );
        Assert.Null( bare.SizeBounds );

        s
            .Press( 100, 100 )
            .Move( 260, 190 );

        Assert.Null( Visual( s )
            .Size );

        // The reload cancels the drag under way; its release picks nothing, and the next drag shows its size again.
        s.App.ApplyConfiguration( new AppConfig { Capture = new( ) { RegionReview = false } } );
        s
            .Release( )
            .Press( 100, 100 )
            .Move( 260, 190 );

        Assert.Equal( "160 × 90", Visual( s )
            .Size );

        var waiting = Scenario.Start( hidden );
        waiting.App.DirectCapture = true;
        waiting.Command( CommandNames.CaptureSelection );
        Assert.Equal( "Freezing the screen…", Visual( waiting )
            .Legend );
    }

    /// <summary>Switched on, the loupe sits beside the pointer while a region is dragged, as in wayscriber; not before the drag, nor after it.</summary>
    [Fact]
    public void TheLoupeFollowsADragWhenSwitchedOn( )
    {
        var s = Picking( new( ) { RegionReview = false, ShowRegionLoupe = true } );
        Assert.Null( Loupe( s ) );

        s
            .Press( 100, 100 )
            .Move( 260, 190 );

        var loupe = Loupe( s )!;
        Assert.Equal( (new Point2( 260, 190 ), new Rect2( 278, 208, 378, 332 )), (Assert.IsType<LoupeVisual>( loupe.Payload )
            .Pointer, loupe.Bounds) );

        // By the bottom-right corner it flips above and left of the pointer.
        s.Move( 780, 590 );
        Assert.Equal( new Rect2( 662, 448, 762, 572 ), Loupe( s )!.Bounds );

        s.Key( TestKeys.Escape );
        Assert.Null( Loupe( s ) );
    }

    [Fact]
    public void TheLoupeIsOffByDefaultAndAReloadTurnsItOn( )
    {
        var s = Picking( );
        s
            .Press( 100, 100 )
            .Move( 260, 190 );

        Assert.Null( Loupe( s ) );

        s.App.ApplyConfiguration( new AppConfig { Capture = new( ) { RegionReview = false, ShowRegionLoupe = true } } );
        s
            .Release( )
            .Press( 100, 100 )
            .Move( 260, 190 );

        Assert.NotNull( Loupe( s ) );
    }
}
