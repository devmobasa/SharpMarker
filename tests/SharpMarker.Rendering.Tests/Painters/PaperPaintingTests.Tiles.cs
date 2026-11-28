using System.Collections.Immutable;
using SharpMarker.Domain;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed partial class PaperPaintingTests
{
    private const int MovedFrames = 30;

    /// <summary>
    /// The paper of the thirty-one frames measured, repeating the board's tile: its paints and shaders, about 300 bytes a frame, where drawing
    /// a new tile for each repaint allocated about 3 KB a frame.
    /// </summary>
    private const long RepeatedPaperBudgetBytes = (MovedFrames + 1) * 1024;

    /// <summary>
    /// A box moved over dense paper repaints only around it and repeats the tile made for the board, instead of drawing a new tile for every
    /// little repaint. The frames match fresh full frames.
    /// </summary>
    [Fact]
    public void MovingABoxOverDensePaperRepeatsTheBoardsTile( )
    {
        var dense = Backdrop.Of( BoardLook.Solid( White ) with { Paper = new( PaperKind.IsometricDots, Paper.MinSpacing ) }, new InheritBackground( ) );
        var plain = Backdrop.Of( BoardLook.Solid( White ), new InheritBackground( ) );

        var paper = MovedBoxBytes( dense ) - MovedBoxBytes( plain );

        Assert.True( paper < RepeatedPaperBudgetBytes, $"The paper of {MovedFrames + 1} frames of a moved box allocated {paper} bytes." );
    }

    /// <summary>The bytes thirty-one frames of a box moved by a pixel a frame allocate, over this board.</summary>
    private static long MovedBoxBytes( Backdrop board )
    {
        var box = ComposerTests.Box( 100, 100 );
        var frames = Enumerable
            .Range( 0, MovedFrames + 1 )
            .Select( index => ComposerTests.Frame( [box with { Placement = new( new( 100 + index, 100 ), 0 ) }], backdrop: board ) )
            .ToArray( );

        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = ComposerTests.Target( );
        using var fresh = new FrameComposer( text );
        using var full = ComposerTests.Target( );
        var viewport = new Viewport( new( 400, 300 ) );
        foreach ( var frame in frames )
        {
            composer.Render( target, frame, viewport );
        }

        fresh.Render( full, frames[^1], viewport );
        Assert.Equal( full.Bytes, target.Bytes );

        return AllocationMeasurement.Minimum( ( ) =>
        {
            foreach ( var frame in frames )
            {
                composer.Render( target, frame, viewport );
            }
        } );
    }
}
