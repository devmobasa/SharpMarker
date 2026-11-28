using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// The copy flash paints only its outline, so each of its frames damages the bands along its edges, never the whole output and never more
/// than its own bounds. Every frame it leaves matches a fresh full frame, at whole and fractional scales and when turned.
/// </summary>
public sealed class CopyFlashDamageTests( ITestOutputHelper output )
{
    private const int OutputWidth = 1280;

    private const int OutputHeight = 800;

    /// <summary>How far damage may reach past a node's bounds: the two pixels chrome damage adds for smoothing, and one more rounding out.</summary>
    private const float Allowance = 3;

    private static readonly Rect2 Drawn = new( 200, 150, 1000, 650 );

    /// <summary>
    /// Where cut shapes were, nothing else is drawn, so as the outline fades and goes each frame recomposes its edges and not what lies inside:
    /// a sixth of its bounds at most.
    /// </summary>
    [Theory]
    [InlineData( 1f )]
    [InlineData( 5f / 3f )]
    public void FadingAndGoingDamageOnlyTheOutlinesEdges( float scale )
    {
        var s = Selected( );
        using var frames = new IncrementalFrames( OutputWidth, OutputHeight, scale );
        frames.Render( s );
        Clipboard( s, TestKeys.CtrlX );
        var flash = FlashBounds( s, scale );
        frames.Render( s );

        foreach ( var step in new[] { 16, 160, 200 } )
        {
            s.Advance( step );
            frames.Render( s );
            var damaged = Within( frames.Regions, flash );
            output.WriteLine( $"After {step} ms more, {damaged} of the {Area( flash )} pixels in the flash's bounds were damaged." );
            Assert.True( damaged < Area( flash ) / 6, $"A flash frame damaged {damaged} pixels." );
            Assert.DoesNotContain( frames.Regions, region => region.Contains( new( Drawn.Center.X * scale, Drawn.Center.Y * scale ) ) );
        }

        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is CopyFlashVisual );
    }

    /// <summary>
    /// Around copied shapes that stay selected, the selection frame the outline's edges cross is redrawn whole, as any chrome damage crosses is,
    /// so a frame also covers the selection frame and its rotation handle; nothing beyond them and the flash.
    /// </summary>
    [Fact]
    public void AroundASelectionTheDamageStaysInsideTheFlashAndTheSelectionFrame( )
    {
        var s = Selected( );
        using var frames = new IncrementalFrames( OutputWidth, OutputHeight );
        frames.Render( s );
        Clipboard( s, TestKeys.CtrlC );
        var flash = FlashBounds( s, 1 );
        var shown = flash.Union( Assert.Single( s.App.Build( ), node => node.Payload is SelectionFrameVisual )
            .Bounds );

        frames.Render( s );

        foreach ( var step in new[] { 16, 160, 200 } )
        {
            s.Advance( step );
            frames.Render( s );
            Assert.All( frames.Regions, region => Assert.True( region.Intersect( flash ) is null || Contains( shown, region ), $"{region} left the flash." ) );
        }
    }

    [Fact]
    public void ATurnedOutlineAtAFractionalScaleMatchesFreshFrames( )
    {
        var s = Selected( )
            .Command( CommandNames.RotateSelectionClockwise );

        using var frames = new IncrementalFrames( OutputWidth, OutputHeight, 5f / 3f );
        frames.Render( s );
        Clipboard( s, TestKeys.CtrlX );
        frames.Render( s );

        foreach ( var step in new[] { 16, 160, 200 } )
        {
            s.Advance( step );
            frames.Render( s );
        }

        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is CopyFlashVisual );
    }

    /// <summary>A large rectangle drawn on a whiteboard and selected.</summary>
    private static Scenario Selected( ) => Scenario
        .Start( Scenario.StillToolbar( ), size: new( OutputWidth, OutputHeight ) )
        .Command( CommandNames.ToggleWhiteboard )
        .Command( CommandNames.EnterRectangleMode )
        .Press( Drawn.Left, Drawn.Top )
        .Move( Drawn.Right, Drawn.Bottom )
        .Release( )
        .Command( CommandNames.EnterSelectMode )
        .Command( CommandNames.SelectAllObjects );

    /// <summary>Copies or cuts the selection with <paramref name="chord"/>, and completes it as published.</summary>
    private static void Clipboard( Scenario s, string chord )
    {
        s
            .Key( chord )
            .Key( chord, false );

        var copy = Assert.Single( s.Effects.OfType<CopyShapes>( ) );
        s.Complete( copy, new CopiedShapes( s.Scene.Id, copy.Shapes, copy.Cut, true ) );
    }

    /// <summary>The flash's bounds on the output, in device pixels.</summary>
    private static Rect2 FlashBounds( Scenario s, float scale )
    {
        var bounds = Assert.Single( s.App.Build( ), node => node.Payload is CopyFlashVisual ).Bounds;

        return new( bounds.Left * scale, bounds.Top * scale, bounds.Right * scale, bounds.Bottom * scale );
    }

    /// <summary>How much of <paramref name="bounds"/> the damage covers; the copy's notice and toolbar change elsewhere.</summary>
    private static float Within( ImmutableArray<Rect2> regions, Rect2 bounds ) => regions
        .Select( region => region.Intersect( bounds ) )
        .Sum( part => part is { } covered ? Area( covered ) : 0 );

    private static float Area( Rect2 box ) => box.Width * box.Height;

    /// <summary>Whether <paramref name="region"/> lies inside <paramref name="area"/>, give or take the allowance.</summary>
    private static bool Contains( Rect2 area, Rect2 region ) => area
        .Inflate( Allowance )
        .Intersect( region ) == region;
}
