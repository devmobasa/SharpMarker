using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// However the region picker leaves the stack, it ends as its own exits end it: the freeze it waits for is cancelled, so a reopened picker
/// asks afresh instead of taking the old pixels, the freeze it caused ends, and the cursor resets.
/// </summary>
public sealed class RegionPickerTeardownTests
{
    [Theory]
    [InlineData( "hide" )]
    [InlineData( "scene" )]
    [InlineData( "output" )]
    [InlineData( "resize" )]
    public void APickerClosedAnyWayEndsTheFreezeItWaitsFor( string way )
    {
        var s = Picking( );
        var waiting = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );

        var closed = Close( s, way );

        Assert.DoesNotContain( TestSurfaceNames.RegionPicker, s.Surfaces );
        Assert.False( s.App.State.Operations.IsBusy( OperationSlot.ZoomFreeze ) );
        Assert.Contains( closed.Effects.OfType<CancelOperation>( ), cancel => cancel.Operation == waiting.Operation );
        Assert.Contains( new SetCursor( "default" ), closed.Effects );

        s.Command( CommandNames.CaptureSelection );
        var fresh = s.Effects
            .OfType<CaptureBackground>( )
            .Last( );

        Assert.NotEqual( waiting.Operation, fresh.Operation );
    }

    [Theory]
    [InlineData( "hide" )]
    [InlineData( "scene" )]
    [InlineData( "output" )]
    [InlineData( "resize" )]
    public void APickerClosedAnyWayEndsTheFreezeItCaused( string way )
    {
        var s = Picking( );
        var capture = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        s.Complete( capture, new FrozenCaptured( s.Scene.Id, new( new AssetId( new string( 'e', 64 ) ), true ), new byte[] { 1 } ) );
        Assert.NotNull( s.App.State.Viewport.Frozen );

        var closed = Close( s, way );

        Assert.DoesNotContain( TestSurfaceNames.RegionPicker, s.Surfaces );
        Assert.Null( s.App.State.Viewport.Frozen );
        Assert.Contains( new ClearFrozenAsset( ), closed.Effects );
        Assert.Contains( new SetCursor( "default" ), closed.Effects );
    }

    private static Scenario Picking( )
    {
        var s = Scenario.Start( new( ) { Capture = new( ) { RegionReview = false } } );
        s.App.DirectCapture = true;
        s.Command( CommandNames.CaptureSelection );
        Assert.Contains( TestSurfaceNames.RegionPicker, s.Surfaces );

        return s;
    }

    /// <summary>
    /// Closes the open picker by hiding the overlay, by a new page asked for from outside, by moving to another monitor, or by a new size or
    /// scale of the output, which ends the freeze it picks over.
    /// </summary>
    private static Outcome Close( Scenario s, string way ) => way switch
    {
        "hide" => s.App.Suspend( ),
        "scene" => s.App.Execute( CommandNames.NewScene ),
        "resize" => s.App.ResizeViewport( new( 1024, 700 ) ),
        _ => s.App.PrepareOutputMove( )
    };
}
