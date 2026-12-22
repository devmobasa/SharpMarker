using SharpMarker.Domain;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>
/// The decoded pictures of shapes, within a byte budget, least recently used first out. The pictures that one frame paints together, such as
/// a pile of screenshots, may need more than the budget. Letting one go for the next would then ask for it again in the next frame, without
/// end, so where <paramref name="reduces"/> is set they are kept as smaller copies instead: no larger than they are shown, and smaller by one
/// factor for all of them where even that does not fit. Pictures that no frame paints together keep their full size and take turns.
/// </summary>
internal sealed class PictureCopies( long budget, bool reduces ) : IDisposable
{
    private const int BytesPerPixel = 4;

    /// <summary>How much larger than when it was reduced a picture must be shown before its pixels are asked for again.</summary>
    private const float SharperBy = 1.01f;

    /// <summary>A picture as kept, the size it was decoded at, and the scale it was shown at when it was reduced, or 0 at full size.</summary>
    private sealed record Copy( SKImage Image, int FullWidth, int FullHeight, float ReducedFor ) : IDisposable
    {
        internal Vector2 Scale => new( Image.Width / ( float ) FullWidth, Image.Height / ( float ) FullHeight );

        internal long Bytes => ( long ) Image.Width * Image.Height * BytesPerPixel;

        internal double FullBytes => ( double ) FullWidth * FullHeight * BytesPerPixel;

        public void Dispose( ) => Image.Dispose( );
    }

    private readonly NativeCache<AssetId, Copy> _copies = new( budget );

    /// <summary>The pictures the current frame has painted.</summary>
    private readonly HashSet<AssetId> _used = [];

    /// <summary>The largest scale each picture was shown at since the zoom changed, where 1 shows a pixel of it on one of the output.</summary>
    private readonly Dictionary<AssetId, float> _shown = [];

    private float _zoom;

    internal CacheUsage Usage => _copies.Usage;

    /// <summary>Starts a paint at this zoom; at another one than before, pictures are shown at other sizes.</summary>
    internal void ShowAt( float zoom )
    {
        if ( zoom != _zoom )
        {
            _shown.Clear( );
            _zoom = zoom;
        }
    }

    /// <summary>A picture as kept, without using it.</summary>
    internal SKImage? Find( AssetId asset ) => _copies.TryGet( asset, out var copy ) ? copy.Image : null;

    /// <summary>How much smaller than the picture its copy is, along each side.</summary>
    internal Vector2 ScaleOf( AssetId asset ) => _copies.TryGet( asset, out var copy ) ? copy.Scale : new( 1, 1 );

    /// <summary>Whether a picture is kept smaller than it is shown now, although it was large enough when it was reduced.</summary>
    internal bool IsTooSmall( AssetId asset ) => _copies.TryGet( asset, out var copy ) &&
                                                 copy.ReducedFor > 0 &&
                                                 _shown.GetValueOrDefault( asset ) > copy.ReducedFor * SharperBy;

    /// <summary>
    /// A kept picture to paint, of which <paramref name="crop"/>, or all of it, fills <paramref name="area"/> of the output; none when it is not
    /// kept.
    /// </summary>
    internal SKImage? Use( AssetId asset, Rect2? crop, SKRect area )
    {
        if ( !_copies.TryGet( asset, out var copy ) )
        {
            return null;
        }

        Note( asset, copy, crop, area );

        return copy.Image;
    }

    /// <summary>Takes over a picture just decoded and gives what is kept of it to paint, as <see cref="Use"/> does.</summary>
    internal SKImage Keep( AssetId asset, SKImage image, Rect2? crop, SKRect area )
    {
        var copy = new Copy( image, image.Width, image.Height, 0 );
        Note( asset, copy, crop, area );
        if ( reduces )
        {
            copy = MakeRoom( asset, copy );
        }

        _copies.Put( asset, copy, copy.Bytes );

        return copy.Image;
    }

    private void Note( AssetId asset, Copy copy, Rect2? crop, SKRect area )
    {
        var width = crop?.Width ?? copy.FullWidth;
        var height = crop?.Height ?? copy.FullHeight;
        var scale = Math.Clamp( MathF.Max( area.Width / width, area.Height / height ), 0, 1 );
        _used.Add( asset );
        _shown[asset] = MathF.Max( scale, _shown.GetValueOrDefault( asset ) );
    }

    /// <summary>Reduces the pictures of this frame, the new one too, when they do not all fit, and gives the new one as it is to be kept.</summary>
    private Copy MakeRoom( AssetId asset, Copy added )
    {
        double held = added.Bytes;
        var needed = SizeAsShown( asset, added );
        foreach ( var id in _used )
        {
            if ( id != asset && _copies.TryGet( id, out var copy ) )
            {
                held += copy.Bytes;
                needed += SizeAsShown( id, copy );
            }
        }

        if ( held <= budget )
        {
            return added;
        }

        var factor = ( float ) Math.Min( 1, Math.Sqrt( budget / needed ) );
        foreach ( var id in _used )
        {
            if ( id != asset && _copies.TryGet( id, out var copy ) && Reduced( id, copy, factor ) is { } smaller )
            {
                _copies.Put( id, smaller, smaller.Bytes );
            }
        }

        if ( Reduced( asset, added, factor ) is not { } reduced )
        {
            return added;
        }

        added.Dispose( );

        return reduced;
    }

    /// <summary>The scale a picture is shown at, or that of its copy when that is smaller.</summary>
    private float NeededScale( AssetId asset, Copy copy ) => MathF.Min( _shown.GetValueOrDefault( asset, 1 ), copy.Scale.X );

    private double SizeAsShown( AssetId asset, Copy copy )
    {
        var scale = NeededScale( asset, copy );

        return copy.FullBytes * scale * scale;
    }

    /// <summary>A copy at the scale the picture is shown at, times <paramref name="factor"/>; none when it is no larger already.</summary>
    private Copy? Reduced( AssetId asset, Copy copy, float factor )
    {
        var scale = NeededScale( asset, copy ) * factor;
        var width = Math.Max( 1, ( int ) (copy.FullWidth * scale) );
        var height = Math.Max( 1, ( int ) (copy.FullHeight * scale) );
        if ( width >= copy.Image.Width && height >= copy.Image.Height )
        {
            return null;
        }

        using var pixels = new SKBitmap( );
        if ( !pixels.TryAllocPixels( new( width, height, SKColorType.Bgra8888, SKAlphaType.Premul ) ) )
        {
            return null;
        }

        using ( var canvas = new SKCanvas( pixels ) )
        {
            using var paint = new SKPaint { BlendMode = SKBlendMode.Src };
            canvas.DrawImage( copy.Image, SKRect.Create( width, height ), new SKSamplingOptions( SKFilterMode.Linear, SKMipmapMode.Linear ), paint );
        }

        pixels.SetImmutable( );

        return new( SKImage.FromBitmap( pixels ), copy.FullWidth, copy.FullHeight, _shown.GetValueOrDefault( asset, 1 ) );
    }

    internal void Remove( AssetId asset ) => _copies.Remove( asset );

    internal void Retain( IReadOnlySet<AssetId> live )
    {
        _copies.Retain( live );
        foreach ( var asset in _shown.Keys )
        {
            if ( !live.Contains( asset ) )
            {
                _shown.Remove( asset );
            }
        }
    }

    /// <summary>Ends a frame: what the budget no longer holds goes, but for the last picture used.</summary>
    internal void EndFrame( )
    {
        _used.Clear( );
        _copies.Trim( keepLast: true );
    }

    public void Dispose( ) => _copies.Dispose( );
}
