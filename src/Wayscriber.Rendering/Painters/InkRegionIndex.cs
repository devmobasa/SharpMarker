using SkiaSharp;
using Wayscriber.Domain;
using Wayscriber.Interaction.Boards;

namespace Wayscriber.Rendering.Painters;

/// <summary>
/// Shared 32-point blocks retain geometric bounds; localized painting includes joins and crossing segments. It indexes the blocks of one
/// ink as it grows, and its owner clears it when the ink is another, has fewer points or no longer passes where it ended.
/// </summary>
internal sealed class InkRegionIndex
{
    private readonly record struct Bucket( int First, int Last, Rect2 Bounds );

    private readonly List<Bucket> _buckets = [];

    private readonly List<InkBlock> _newBlocks = [];

    private int _indexed;

    internal void Clear( )
    {
        _buckets.Clear( );
        _newBlocks.Clear( );
        _indexed = 0;
    }

    private void Refresh( InkVisual ink )
    {
        _newBlocks.Clear( );
        for ( var block = ink.Blocks; block is not null && block.Count > _indexed; block = block.Previous )
        {
            _newBlocks.Add( block );
        }

        for ( var index = _newBlocks.Count - 1; index >= 0; index-- )
        {
            var block = _newBlocks[index];
            var first = block.Previous?.Count ?? 0;
            var bounds = Bounds( ink, Math.Max( 0, first - 1 ), block.Count - 1 );
            _buckets.Add( new( first, block.Count - 1, bounds ) );
        }

        _indexed = ink.Blocks?.Count ?? 0;
    }

    internal SKPath Build( InkVisual ink, Rect2 sceneRegion, float reach = 0 )
    {
        Refresh( ink );
        var origin = ink.Prototype.Placement.Origin;
        var local = sceneRegion.Translate( new( -origin.X, -origin.Y ) );
        var padding = Math.Max( ink.Prototype.Style.Width * 4 + 2, reach );
        using var path = new SKPathBuilder( );
        (int First, int Last)? range = null;
        foreach ( var bucket in _buckets )
        {
            Include( bucket );
        }

        if ( ink.Count > _indexed )
        {
            Include( new( _indexed, ink.Count - 1, Bounds( ink, Math.Max( 0, _indexed - 1 ), ink.Count - 1 ) ) );
        }

        Flush( );

        return path.Snapshot( );

        void Include( Bucket bucket )
        {
            if ( bucket
                    .Bounds.Inflate( padding )
                    .Intersect( local ) is null )
            {
                return;
            }

            var first = Math.Max( 0, bucket.First - 2 );
            var last = Math.Min( ink.Count - 1, bucket.Last + 2 );
            if ( range is { } previous && first > previous.Last + 1 )
            {
                Flush( );
            }

            range = range is { } held ? (held.First, last) : (first, last);
        }

        void Flush( )
        {
            if ( range is not { } held )
            {
                return;
            }

            path.MoveTo( RenderPrimitives.Point( ink.PointAt( held.First ) ) );
            for ( var index = held.First + 1; index <= held.Last; index++ )
            {
                path.LineTo( RenderPrimitives.Point( ink.PointAt( index ) ) );
            }

            range = null;
        }
    }

    private static Rect2 Bounds( InkVisual ink, int first, int last )
    {
        var bounds = Rect2.FromPoints( ink.PointAt( first ), ink.PointAt( first ) );
        for ( var index = first + 1; index <= last; index++ )
        {
            var point = ink.PointAt( index );
            bounds = bounds.Union( Rect2.FromPoints( point, point ) );
        }

        return bounds;
    }
}
