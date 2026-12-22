using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Runtime.Core;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

public sealed partial class ShapePainter
{
    /// <summary>A picture to paint, of which <paramref name="crop"/>, or all of it, fills <paramref name="area"/> of the output.</summary>
    private SKImage? Image( AssetId asset, Rect2? crop, SKRect area )
    {
        if ( _source.Lends )
        {
            return _source.Borrowed( asset );
        }

        if ( _backdrop.ImageOf( asset ) is { } held )
        {
            return held;
        }

        var kept = _images.Use( asset, crop, area );
        if ( kept is not null && !_images.IsTooSmall( asset ) )
        {
            return kept;
        }

        // A copy that has become too small is painted until the pixels asked for again arrive.
        return Decode( asset ) is { } image ? _images.Keep( asset, image, crop, area ) : kept;
    }

    /// <summary>How much smaller than the picture the image painted for it is, along each side.</summary>
    internal Vector2 CopyScale( AssetId asset )
    {
        if ( _source.Lends )
        {
            return _source.CopyScale( asset );
        }

        return _backdrop.ImageOf( asset ) is null ? _images.ScaleOf( asset ) : new( 1, 1 );
    }

    /// <summary>Whether new pixels for a picture would change nothing: it is held, and not smaller than it is shown.</summary>
    internal bool Holds( AssetId asset ) => Decoded( asset ) is not null && !_images.IsTooSmall( asset );

    private SKImage? Decode( AssetId asset )
    {
        if ( _source.Predecoded )
        {
            if ( _source.Decoded( asset ) is not { } raster ||
                 raster.Width <= 0 ||
                 raster.Height <= 0 ||
                 ( long ) raster.Width * raster.Height > 64L * 1024 * 1024 ||
                 raster.Bgra.Length != ( long ) raster.Width * raster.Height * 4 )
            {
                return null;
            }

            using var pixels = new SKBitmap( raster.Width, raster.Height, SKColorType.Bgra8888, SKAlphaType.Premul );
            raster.Bgra.Span.CopyTo( pixels.GetPixelSpan( ) );
            pixels.SetImmutable( );
            var image = SKImage.FromBitmap( pixels );
            if ( image is not null )
            {
                _source.Consumed( asset );
            }

            return image;
        }

        var found = _source.Decoded( asset );
        if ( found is null && _source.Encoded( asset ) is { } bytes )
        {
            found = RasterDecoder.Decode( bytes, _stop );
        }

        if ( found is not { } upright )
        {
            return null;
        }

        using var decoded = new SKBitmap( upright.Width, upright.Height, SKColorType.Bgra8888, SKAlphaType.Premul );
        upright.Bgra.Span.CopyTo( decoded.GetPixelSpan( ) );
        decoded.SetImmutable( );

        return SKImage.FromBitmap( decoded );
    }

    private void MissingImage( SKCanvas canvas, SKRect rectangle )
    {
        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = new SKColor( 150, 150, 150 );
        canvas.DrawRect( rectangle, _paint );
        _paint.Color = new SKColor( 40, 40, 40 );
        _paint.Style = SKPaintStyle.Stroke;
        _paint.StrokeWidth = 2;
        canvas.DrawLine( rectangle.Left, rectangle.Top, rectangle.Right, rectangle.Bottom, _paint );
        canvas.DrawLine( rectangle.Right, rectangle.Top, rectangle.Left, rectangle.Bottom, _paint );
    }

    internal IReadOnlySet<SkiaTextLayoutEngine.TextKey> TextReferences( DocumentVisual document )
    {
        var keys = new HashSet<SkiaTextLayoutEngine.TextKey>( );
        CollectTextReferences( document, keys );

        return keys;
    }

    internal void CollectTextReferences( DocumentVisual document, HashSet<SkiaTextLayoutEngine.TextKey> keys )
    {
        keys.Clear( );
        foreach ( var node in document.Nodes )
        {
            var key = PreviewShape( ( Shape ) node.Payload, document.Preview ) switch
            {
                TextShape text => new SkiaTextLayoutEngine.TextKey( text.Text, text.TextStyle, text.WrapWidth ),
                CalloutShape callout => new( LabelNumber( callout.Number ), CalloutLabelStyle( callout ), null ),
                ArrowShape { Label: { } label } arrow => new( LabelNumber( label ), ArrowLabelStyle( arrow ), null ),
                _ => ( SkiaTextLayoutEngine.TextKey? ) null
            };

            if ( key is { } value )
            {
                keys.Add( value );
            }
        }
    }

    internal void Retain( ImmutableArray<DisplayNode> nodes, IEnumerable<Shape>? live = null, AssetId? background = null )
    {
        var ids = _retainedIds;
        var images = _retainedImages;
        ids.Clear( );
        images.Clear( );
        foreach ( var shape in nodes
                     .Select( node => ( Shape ) node.Payload )
                     .Concat( live ?? [] ) )
        {
            ids.Add( shape.Id );
            if ( shape is ImageShape image )
            {
                images.Add( image.Asset );
            }
        }

        // Another background retained waits for its pixels until its images are invalidated, as one decoded without them does.
        if ( background is { } asset && !_backdrop.Holds( asset ) )
        {
            MoveBackdrop( new BackgroundImageMemo.Pending( asset ) );
        }

        if ( background is null )
        {
            MoveBackdrop( BackgroundImageMemo.Nothing );
        }

        _geometry.ForgetResolvedPreviews( );
        _failed.Retain( ids );
        _geometry.Retain( ids );
        _images.Retain( images );
        _halo.Retain( ids );
        _pressure.Retain( ids );
    }

    /// <summary>
    /// Lets go of everything the last paint kept: the document it sampled for redactions, the shapes it measured, their paths,
    /// failed shapes and previews, and processed redactions. For a painter whose output is kept elsewhere, such as a thumbnail
    /// snapshot. Unlike <see cref="EndFrame"/>, it leaves the shared text cache alone, so it is safe in the middle of a frame.
    /// </summary>
    internal void Forget( )
    {
        _redaction.EndPaint( );
        Covers.Forget( );
        Retain( [] );
        _redaction.ForgetProcessed( );
    }

    public void EndFrame( bool inkVisible = false )
    {
        if ( !inkVisible )
        {
            _liveInk.Forget( );
        }

        _redaction.EndPaint( );
        _geometry.Trim( );
        _images.EndFrame( );
        _halo.Trim( );
        _redaction.Trim( );
        _pressure.Trim( );
        _text.Trim( );
    }

    public void Dispose( )
    {
        _owner.Dispose( );
        _geometry.Dispose( );
        _halo.Dispose( );
        _liveInk.Dispose( );
        _redaction.Dispose( );
        _pressure.Dispose( );
        _images.Dispose( );
        Paper.Dispose( );
        _paint.Dispose( );
        MoveBackdrop( BackgroundImageMemo.Nothing );
    }
}
