using System.Collections.Immutable;
using SharpMarker.Domain;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// Which shapes a preview changes is one rule, an indexed lookup: its own targets and the attached arrows that follow them. A blur keeps
/// to it, so it softens a follower where the follower goes, and asks it once a shape below, so erasing above a blur over a large scene
/// costs nothing per shape beneath.
/// </summary>
public sealed class PreviewTargetTests
{
    private const int ShapesBelow = 3000;

    private const int ErasedFrames = 30;

    /// <summary>
    /// The committed frame and thirty erase frames of damage lists, results and the blur's cache lookups, about 5 KB a frame: below a single
    /// byte a frame for each shape beneath the blur, let alone the enumerator each one cost (96 KB a frame).
    /// </summary>
    private const long ErasingBudgetBytes = 256 * 1024;

    [Fact]
    public void ABlurOverAFollowingArrowSoftensItWhereItGoes( )
    {
        var follower = ComposerTests.Box( 70, 80, new( 220, 10, 10 ) );
        var moved = ComposerTests.Box( 300, 200 );
        var blur = Blur( );
        var shapes = ImmutableArray.Create<Shape>( follower, blur, moved );
        var preview = new MoveVisual( new HashSet<ShapeId> { moved.Id }, new( -40, -20 ), null )
        {
            Followers = ImmutableDictionary<ShapeId, Shape>.Empty.Add( follower.Id, follower with { Placement = new( new( 110, 100 ), 0 ) } )
        };

        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var fresh = new FrameComposer( text );
        using var incremental = ComposerTests.Target( );
        using var full = ComposerTests.Target( );
        var viewport = new Viewport( new( 400, 300 ) );
        var committed = ComposerTests.Frame( shapes );
        composer.Render( incremental, committed, viewport );
        composer.Render( incremental, WithPreview( committed, preview ), viewport );
        fresh.Render( full, WithPreview( committed, preview ), viewport );

        Assert.Equal( full.Bytes, incremental.Bytes );
    }

    [Fact]
    public void ErasingAboveABlurOverALargeSceneAllocatesNothingPerShapeBeneath( )
    {
        var below = Enumerable
            .Range( 0, ShapesBelow )
            .Select( index => ( Shape ) ComposerTests.Box( index % 30 * 15, index / 30 * 15 ) );

        var above = Enumerable
            .Range( 0, ErasedFrames + 1 )
            .Select( index => ( Shape ) ComposerTests.Box( 60 + index, 70 + index ) )
            .ToArray( );

        var shapes = below
            .Append( Blur( ) )
            .Concat( above )
            .ToImmutableArray( );

        var committed = ComposerTests.Frame( shapes );
        var erased = ImmutableStack<ShapeId>.Empty;
        var frames = new ImmutableArray<DisplayNode>[ErasedFrames];
        for ( var index = 0; index < ErasedFrames; index++ )
        {
            erased = erased.Push( above[index].Id );
            frames[index] = WithPreview( committed, new EraseVisual( erased ) );
        }

        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = ComposerTests.Target( );
        var viewport = new Viewport( new( 400, 300 ) );
        composer.Render( target, committed, viewport );
        var bytes = AllocationMeasurement.Minimum( ( ) =>
        {
            composer.Render( target, committed, viewport );
            foreach ( var frame in frames )
            {
                composer.Render( target, frame, viewport );
            }
        } );

        Assert.True( bytes < ErasingBudgetBytes, $"The committed frame and {ErasedFrames} erase frames above a blur allocated {bytes} bytes." );
    }

    /// <summary>The same frame with the same document nodes, previewed: only the preview changes between such frames.</summary>
    private static ImmutableArray<DisplayNode> WithPreview( ImmutableArray<DisplayNode> frame, ShapePreviewVisual preview ) => frame
        .Select( node => node.Payload is DocumentVisual document ? node with { Payload = document with { Preview = preview } } : node )
        .ToImmutableArray( );

    private static RedactionShape Blur( ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( new( 50, 60 ), 0 ),
        Style = ComposerTests.Box( 0, 0 ).Style,
        Area = new( RedactionAreaKind.Rectangle, new( 150, 110 ) ),
        Mode = RedactionMode.Blur,
        Strength = 8
    };
}
