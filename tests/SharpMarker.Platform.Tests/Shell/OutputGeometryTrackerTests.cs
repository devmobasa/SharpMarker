using global::Wayland;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

public sealed class OutputGeometryTrackerTests
{
    [Fact]
    public void RefreshRateIsPublishedWithTheModeOnlyAtDone( )
    {
        var tracker = new OutputGeometryTracker( 4 );
        tracker.SetCurrentMode( 3840, 2160, 60_000 );
        tracker.Commit( );
        tracker.SetCurrentMode( 3840, 2160, 240_000 );
        Assert.Equal( 60_000, tracker.Committed!.RefreshMilliHz );
        tracker.Commit( );
        Assert.Equal( 240_000, tracker.Committed!.RefreshMilliHz );
    }

    [Fact]
    public void GeometryIsPublishedOnlyAtWlOutputDoneAndReplacedAtomically( )
    {
        var tracker = new OutputGeometryTracker( 4 );
        tracker.SetTransform( WlOutput.TransformEnum.Normal );
        tracker.SetCurrentMode( 3840, 2160 );
        tracker.SetOutputName( "DP-1" );
        tracker.SetLogicalPosition( 2304, 0 );
        tracker.SetLogicalSize( 2304, 1296 );
        Assert.Null( tracker.Committed );
        tracker.Commit( );
        var first = Assert.IsType<OutputGeometry>( tracker.Committed );
        Assert.Equal( new OutputGeometry( "DP-1", new PixelSize( 3840, 2160 ), OutputTransform.Normal, new LogicalRect( 2304, 0, 2304, 1296 ) ), first );

        // A scale change arrives as several events; readers keep the old snapshot until done.
        tracker.SetLogicalSize( 1920, 1080 );
        tracker.SetCurrentMode( 2560, 1440 );
        Assert.Same( first, tracker.Committed );
        tracker.Commit( );
        Assert.Equal( new LogicalRect( 2304, 0, 1920, 1080 ), tracker.Committed?.Logical );
        Assert.Equal( new PixelSize( 2560, 1440 ), tracker.Committed?.Mode );
    }

    [Fact]
    public void AbsentXdgOutputCommitsWithoutALogicalRectangle( )
    {
        var tracker = new OutputGeometryTracker( 4 );
        tracker.SetCurrentMode( 1920, 1080 );
        tracker.SetOutputName( "HDMI-A-1" );
        tracker.SetLogicalSize( 1536, 864 ); // Size without position is incomplete.
        tracker.Commit( );
        Assert.Null( tracker.Committed?.Logical );
    }

    [Fact]
    public void WlOutputV4NameWinsAndXdgNameIsOnlyAFallbackForOlderOutputs( )
    {
        var v4 = new OutputGeometryTracker( 4 );
        v4.SetXdgName( "xdg-name" );
        v4.SetOutputName( "DP-1" );
        v4.Commit( );
        Assert.Equal( "DP-1", v4.Committed?.Name );
        var v4WithoutName = new OutputGeometryTracker( 4 );
        v4WithoutName.SetXdgName( "xdg-name" );
        v4WithoutName.Commit( );
        Assert.Null( v4WithoutName.Committed?.Name );
        var v3 = new OutputGeometryTracker( 3 );
        v3.SetXdgName( "DP-2" );
        v3.Commit( );
        Assert.Equal( "DP-2", v3.Committed?.Name );
    }

    [Fact]
    public void EveryProtocolTransformMapsToItsOrientation( )
    {
        (WlOutput.TransformEnum Protocol, OutputTransform Expected)[] cases =
        [
            (WlOutput.TransformEnum.Normal, OutputTransform.Normal), (WlOutput.TransformEnum.D90, OutputTransform.Rotated90),
            (WlOutput.TransformEnum.D180, OutputTransform.Rotated180), (WlOutput.TransformEnum.D270, OutputTransform.Rotated270),
            (WlOutput.TransformEnum.Flipped, OutputTransform.Flipped), (WlOutput.TransformEnum.Flipped90, OutputTransform.Flipped90),
            (WlOutput.TransformEnum.Flipped180, OutputTransform.Flipped180), (WlOutput.TransformEnum.Flipped270, OutputTransform.Flipped270),
        ];

        foreach ( var (protocol, expected) in cases )
        {
            Assert.Equal( expected, OutputGeometryTracker.MapTransform( protocol ) );
        }
    }

    [Fact]
    public void UnknownTransformLeavesTheNativeOrientationUnknown( )
    {
        var tracker = new OutputGeometryTracker( 4 );
        tracker.SetCurrentMode( 1920, 1080 );
        tracker.SetTransform( ( WlOutput.TransformEnum ) 99 );
        tracker.Commit( );
        Assert.Null( tracker.Committed?.Transform );
        Assert.Null( tracker.Committed?.OrientedMode );
    }
}
