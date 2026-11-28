using SharpMarker.Domain;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>
/// The colour picker's wheel images, one per lightness step and pixel size. Dragging hue or chroma keeps the lightness, so it reuses its
/// image; a lightness drag paints one image per step it crosses and keeps the few most recent, so moving back reuses them.
/// </summary>
internal sealed class ChromaWheelImages : IDisposable
{
    /// <summary>The images kept, most recently used last.</summary>
    private const int Kept = 4;

    private readonly List<(int Step, int Side, SKImage Image)> _images = [];

    private byte[] _pixels = [];

    /// <summary>The wheel at the lightness step nearest <paramref name="lightness"/>, <paramref name="side"/> device pixels wide.</summary>
    internal SKImage Image( double lightness, int side )
    {
        var step = ChromaWheel.Step( lightness );
        var index = IndexOf( step, side );
        if ( index >= 0 )
        {
            var found = _images[index];
            _images.RemoveAt( index );
            _images.Add( found );

            return found.Image;
        }

        var painted = Paint( step, side );
        _images.Add( (step, side, painted) );
        Evict( );

        return painted;
    }

    private int IndexOf( int step, int side )
    {
        for ( var index = 0; index < _images.Count; index++ )
        {
            if ( _images[index].Step == step && _images[index].Side == side )
            {
                return index;
            }
        }

        return -1;
    }

    private SKImage Paint( int step, int side )
    {
        var length = side * side * ChromaWheel.BytesPerPixel;
        if ( _pixels.Length < length )
        {
            _pixels = new byte[length];
        }

        ChromaWheel.Paint( _pixels, side, ChromaWheel.StepLightness( step ) );
        var info = new SKImageInfo( side, side, SKColorType.Bgra8888, SKAlphaType.Premul );

        return SKImage.FromPixelCopy( info, _pixels.AsSpan( 0, length ) );
    }

    private void Evict( )
    {
        while ( _images.Count > Kept )
        {
            _images[0]
                .Image.Dispose( );

            _images.RemoveAt( 0 );
        }
    }

    public void Dispose( )
    {
        foreach ( var image in _images )
        {
            image.Image.Dispose( );
        }

        _images.Clear( );
    }
}
