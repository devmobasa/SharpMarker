using System.Collections.Immutable;
using System.Diagnostics;
using SharpMarker.Domain;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class NativeCacheTests
{
    private const int CyclicEntries = 20;

    private const int FittingEntries = 10;

    private const long EntryBytes = 100;

    private const int ScaleEntries = 100_000;

    /// <summary>
    /// Evicting the least recently used of 50,000 entries, 50,000 times: a scan of every entry for each would take seconds; a list takes a few
    /// milliseconds.
    /// </summary>
    private const double ScaleMilliseconds = 1000;

    private const int PageBoxes = 2000;

    private const int FittingBoxes = 1600;

    /// <summary>A box's path as the path cache charges it.</summary>
    private const long BoxPathBytes = 256;

    /// <summary>What building a path again allocates, its builder, path and cache entry: about 300 bytes.</summary>
    private const long PathBuildBytes = 400;

    [Fact]
    public void EvictionRetirementTrimAndContextDisposalReleaseRealNativeHandles( )
    {
        using var cache = new NativeCache<int, SKPath>( 150 );
        using var builder = new SKPathBuilder( );
        builder.AddRect( SKRect.Create( 20, 20 ) );
        var oldest = builder.Detach( );
        cache.Put( 1, oldest, 100 );
        Assert.NotEqual( IntPtr.Zero, oldest.Handle );
        var recent = new SKPath( );
        cache.Put( 2, recent, 100 );
        Assert.Equal( IntPtr.Zero, oldest.Handle );
        Assert.NotEqual( IntPtr.Zero, recent.Handle );
        cache.Retain( new HashSet<int>( ) );
        Assert.Equal( IntPtr.Zero, recent.Handle );
        var oversize = new SKPath( );
        cache.Put( 3, oversize, 1000 );
        Assert.NotEqual( IntPtr.Zero, oversize.Handle );
        cache.Trim( );
        Assert.Equal( IntPtr.Zero, oversize.Handle );
        var last = new SKPath( );
        cache.Put( 4, last, 100 );
        cache.Dispose( );
        Assert.Equal( IntPtr.Zero, last.Handle );
    }

    /// <summary>
    /// Frames that ask for more entries than fit, in the same order each time, as full repaints do, find those the budget holds: the frame's
    /// own entries outrank new ones, which are lent to their draw and released at the next, so the budget still bounds what is kept.
    /// </summary>
    [Fact]
    public void ACyclicFrameBeyondTheBudgetKeepsWhatFitsAndLendsTheRest( )
    {
        using var cache = new NativeCache<int, SKPath>( FittingEntries * EntryBytes, keepsFrame: true );
        AskInOrder( cache );
        cache.Trim( );

        var hits = AskInOrder( cache );

        Assert.Equal( FittingEntries, hits );
        Assert.InRange( cache.Usage.Bytes, 0, FittingEntries * EntryBytes + EntryBytes );
        cache.Trim( );
        Assert.Equal( new CacheUsage( FittingEntries, FittingEntries * EntryBytes ), cache.Usage );
    }

    [Fact]
    public void ALentEntryIsReleasedByTheNextThatDoesNotFit( )
    {
        using var cache = new NativeCache<int, SKPath>( EntryBytes, keepsFrame: true );
        cache.Put( 1, new SKPath( ), EntryBytes );
        var lent = new SKPath( );
        cache.Put( 2, lent, EntryBytes );

        Assert.True( cache.TryGet( 2, out var borrowed ) );
        Assert.Same( lent, borrowed );
        cache.Put( 3, new SKPath( ), EntryBytes );
        Assert.Equal( IntPtr.Zero, lent.Handle );
        Assert.True( cache.TryGet( 1, out _ ) );
    }

    [Fact]
    public void EvictingTheLeastRecentlyUsedEntryDoesNotScanTheCache( )
    {
        using var cache = new NativeCache<int, Counted>( ScaleEntries / 2 );
        var started = Stopwatch.GetTimestamp( );
        for ( var key = 0; key < ScaleEntries; key++ )
        {
            cache.Put( key, new( ), 1 );
        }

        var elapsed = Stopwatch.GetElapsedTime( started ).TotalMilliseconds;

        Assert.Equal( new CacheUsage( ScaleEntries / 2, ScaleEntries / 2 ), cache.Usage );
        Assert.True( cache.TryGet( ScaleEntries - 1, out _ ) );
        Assert.False( cache.TryGet( ScaleEntries / 2 - 1, out _ ) );
        Assert.True( elapsed < ScaleMilliseconds, $"{ScaleEntries} puts into a cache of {ScaleEntries / 2} took {elapsed:F0} ms." );
    }

    /// <summary>
    /// Full repaints of a page whose paths outgrow the budget build again only the paths that do not fit, not every path of the page, as
    /// recency alone did when each repaint evicted the paths the next one asked for first.
    /// </summary>
    [Fact]
    public void FullRepaintsBeyondThePathBudgetBuildOnlyThePathsThatDoNotFit( )
    {
        var boxes = Enumerable
            .Range( 0, PageBoxes )
            .Select( index => ( Shape ) ComposerTests.Box( index % 50 * 7, index / 50 * 7 ) )
            .ToImmutableArray( );

        var frame = ComposerTests.Frame( boxes );
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, budgets: new( Paths: FittingBoxes * BoxPathBytes ) );
        using var target = ComposerTests.Target( );
        var viewport = new Viewport( new( 400, 300 ) );
        composer.Render( target, frame, viewport );
        composer.Render( target, frame, viewport, forceFull: true );

        var full = AllocationMeasurement.Minimum( ( ) => composer.Render( target, frame, viewport, forceFull: true ) );
        using var roomy = new FrameComposer( text );
        roomy.Render( target, frame, viewport );
        roomy.Render( target, frame, viewport, forceFull: true );
        var cached = AllocationMeasurement.Minimum( ( ) => roomy.Render( target, frame, viewport, forceFull: true ) );

        var rebuilt = full - cached;
        Assert.True( rebuilt < (PageBoxes - FittingBoxes) * PathBuildBytes, $"A repaint beyond the budget allocated {full} bytes, {cached} within it." );
    }

    /// <summary>
    /// Entries larger than the whole budget, alone or among ones that fit, are lent and never kept: the cache holds the budget and at most one
    /// lent entry beyond it, and the entry each draw has just asked for is still alive while it draws.
    /// </summary>
    [Theory]
    [InlineData( new[] { 1500L, 1500L } )]
    [InlineData( new[] { 1500L, 1500L, 1500L } )]
    [InlineData( new[] { 400L, 1500L, 400L, 400L, 1500L, 300L, 1200L, 200L } )]
    public void OversizedEntriesInAFrameAreLentAndNeverKept( long[] sizes )
    {
        using var cache = new NativeCache<int, SKPath>( FittingEntries * EntryBytes, keepsFrame: true );
        var largest = sizes.Max( );
        for ( var key = 0; key < sizes.Length; key++ )
        {
            var path = new SKPath( );
            cache.Put( key, path, sizes[key] );

            Assert.True( cache.TryGet( key, out var drawn ) );
            Assert.Same( path, drawn );
            Assert.NotEqual( IntPtr.Zero, drawn.Handle );
            Assert.InRange( cache.Usage.Bytes, 0, FittingEntries * EntryBytes + largest );
        }

        cache.Trim( );
        Assert.InRange( cache.Usage.Bytes, 0, FittingEntries * EntryBytes );
    }

    /// <summary>
    /// A painter drawing strokes whose paths are each larger than its path budget keeps none of them past its draw, holds at most the budget
    /// and one lent path, and draws every one: the frame matches one painted within a budget that holds them all.
    /// </summary>
    [Theory]
    [InlineData( 2 )]
    [InlineData( 3 )]
    public void StrokesLargerThanThePathBudgetAreDrawnAndLent( int strokes )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var painter = new SharpMarker.Rendering.Painters.ShapePainter( text, budgets: new( Paths: LongStrokeBudgetBytes ) );
        using var roomy = new SharpMarker.Rendering.Painters.ShapePainter( text );
        using var lent = ComposerTests.Target( );
        using var kept = ComposerTests.Target( );
        using var lentCanvas = new SKCanvas( lent );
        using var keptCanvas = new SKCanvas( kept );
        var style = ComposerTests.Box( 0, 0 ).Style with { Fill = null };

        for ( var index = 0; index < strokes; index++ )
        {
            var stroke = LongStroke( style, index );
            painter.Paint( lentCanvas, stroke );
            roomy.Paint( keptCanvas, stroke );

            Assert.InRange( painter.PathUsage.Bytes, 0, LongStrokeBudgetBytes + LongStrokePathBytes );
        }

        painter.EndFrame( );
        Assert.InRange( painter.PathUsage.Bytes, 0, LongStrokeBudgetBytes );
        Assert.Equal( kept.Bytes, lent.Bytes );
    }

    private const int LongStrokePoints = 5000;

    /// <summary>A long stroke's path as the path cache charges it: sixteen bytes a point and 128 more.</summary>
    private const long LongStrokePathBytes = LongStrokePoints * 16L + 128;

    private const long LongStrokeBudgetBytes = 64 * 1024;

    private static StrokeShape LongStroke( Style style, int index ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( new( 20, 40 + index * 60 ), 0 ),
        Style = style,
        Points = [.. Enumerable.Range( 0, LongStrokePoints ).Select( point => new Point2( point * 0.07f, MathF.Sin( point * 0.05f ) * 20 ) )]
    };

    private static int AskInOrder( NativeCache<int, SKPath> cache )
    {
        var hits = 0;
        for ( var key = 0; key < CyclicEntries; key++ )
        {
            if ( cache.TryGet( key, out _ ) )
            {
                hits++;

                continue;
            }

            cache.Put( key, new SKPath( ), EntryBytes );
        }

        return hits;
    }

    private sealed class Counted : IDisposable
    {
        public void Dispose( )
        {
        }
    }
}
