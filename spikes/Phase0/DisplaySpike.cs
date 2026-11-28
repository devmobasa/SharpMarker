using SkiaSharp;

namespace SharpMarker.Spikes;

internal readonly record struct Rect( float Left, float Top, float Right, float Bottom )
{
    public Rect Union( Rect other ) => new( Math.Min( Left, other.Left ), Math.Min( Top, other.Top ), Math.Max( Right, other.Right ),
        Math.Max( Bottom, other.Bottom ) );

    internal SKRect Skia => new( Left, Top, Right, Bottom );
}

internal enum Layer
{
    Document, Chrome
}

internal sealed record Node( int Id, Rect Bounds, int PaintKey, Layer Layer );

internal sealed record DisplayResult( int Nodes, double DiffP95Ms, int DocumentPaints, int CacheBlits, Rect Damage, bool OutsideDamageUnchanged, bool Passed );

internal static class DisplaySpike
{
    private static Rect? Diff( Node[] before, Node[] after )
    {
        var old = before.ToDictionary( n => n.Id );
        Rect? damage = null;
        foreach ( var node in after )
        {
            if ( old.Remove( node.Id, out var previous ) )
            {
                if ( node == previous )
                {
                    continue;
                }

                damage = damage is { } existing
                    ? existing
                        .Union( previous.Bounds )
                        .Union( node.Bounds )
                    : previous.Bounds.Union( node.Bounds );
            }
            else
            {
                damage = damage is { } existing ? existing.Union( node.Bounds ) : node.Bounds;
            }
        }

        foreach ( var removed in old.Values )
        {
            damage = damage is { } existing ? existing.Union( removed.Bounds ) : removed.Bounds;
        }

        return damage;
    }

    public static DisplayResult Run( )
    {
        var before = Enumerable
            .Range( 0, 10_000 )
            .Select( i => new Node( i, new Rect( i % 100 * 18, i / 100 * 10, i % 100 * 18 + 8, i / 100 * 10 + 5 ), i, Layer.Document ) )
            .Append( new Node( 10_000, new Rect( 100, 100, 400, 140 ), 1, Layer.Chrome ) )
            .ToArray( );

        var after = ( Node[] ) before.Clone( );
        after[^1] = after[^1] with { Bounds = new Rect( 150, 130, 450, 170 ) };
        Rect? damage = null;
        var p95 = Benchmark.P95( ( ) => damage = Diff( before, after ) );
        Benchmark.Require( damage == new Rect( 100, 100, 450, 170 ), "damage is old union new chrome bounds" );
        using var document = SKSurface.Create( new SKImageInfo( 1920, 1080 ) );
        document.Canvas.Clear( SKColors.White );
        using var paint = new SKPaint { Color = SKColors.Gray };
        foreach ( var node in before.Where( n => n.Layer == Layer.Document ) )
        {
            document.Canvas.DrawRect( node.Bounds.Skia, paint );
        }

        using var cache = document.Snapshot( );
        using var frame = SKSurface.Create( new SKImageInfo( 1920, 1080 ) );
        frame.Canvas.DrawImage( cache, 0, 0, new SKSamplingOptions( ) );
        paint.Color = SKColors.Black;
        frame.Canvas.DrawRect( before[^1].Bounds.Skia, paint );
        using var oldImage = frame.Snapshot( );
        using var oldPixels = SKBitmap.FromImage( oldImage );
        frame.Canvas.Save( );
        frame.Canvas.ClipRect( damage!.Value.Skia );
        frame.Canvas.DrawImage( cache, 0, 0, new SKSamplingOptions( ) );
        frame.Canvas.DrawRect( after[^1].Bounds.Skia, paint );
        frame.Canvas.Restore( );
        using var newImage = frame.Snapshot( );
        using var newPixels = SKBitmap.FromImage( newImage );
        var unchanged = true;
        for ( var y = 0; y < 1080; y++ )
        {
            for ( var x = 0; x < 1920; x++ )
            {
                if ( !damage.Value.Skia.Contains( x + .5f, y + .5f ) && oldPixels.GetPixel( x, y ) != newPixels.GetPixel( x, y ) )
                {
                    unchanged = false;
                }
            }
        }

        Benchmark.Require( unchanged, "partial repaint leaves outside pixels unchanged" );

        // Only one document paint; both frames use the same owned immutable raster.
        return new( before.Length, p95, 1, 2, damage.Value, unchanged,
            p95 < 1 );
    }
}
