using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using SkiaSharp;

namespace SharpMarker.Rendering;

/// <summary>Samples only the opening's pixels, with bilinear filtering and retained coordinate maps.</summary>
internal sealed partial class SpotlightSampler : IDisposable
{
    private const int WeightFractionBits = 8;

    private const int WeightScale = 1 << WeightFractionBits;

    private const int ChannelBits = 8;

    private const int RedBlueShiftBits = 16;

    private const int AlphaShiftBits = 24;

    private const uint AlternatingChannels = 0x00ff00ff;

    private const uint RoundingChannels = 0x00800080;

    private const uint AlphaGreenChannels = 0xff00ff00;

    private SKImage? _source;

    private readonly SKPixmap _pixels = new( );

    private bool _hasPixels;

    private int[] _left = [];

    private int[] _right = [];

    private int[] _weights = [];

    private int _firstColumn;

    private int _lastColumn;

    internal bool TrySample( SKImage image, SKBitmap target, SKRect source, SKPixmap? opening = null )
    {
        Prepare( image, target.Width );
        if ( !CanSample( target, opening ) )
        {
            return false;
        }

        MapColumns( source, target.Width );
        SampleRows( target, source, opening );
        target.NotifyPixelsChanged( );

        return true;
    }

    private bool CanSample( SKBitmap target, SKPixmap? opening ) =>
        _hasPixels && _pixels is { ColorType: SKColorType.Bgra8888 or SKColorType.Rgba8888, AlphaType: SKAlphaType.Premul or SKAlphaType.Opaque } &&
        target.ColorType is SKColorType.Bgra8888 or SKColorType.Rgba8888 && target.AlphaType == SKAlphaType.Premul &&
        (opening is null || opening.Width == target.Width && opening.Height == target.Height && opening.BytesPerPixel == sizeof( uint ));

    private void Prepare( SKImage image, int width )
    {
        if ( !ReferenceEquals( _source, image ) )
        {
            _hasPixels = image.PeekPixels( _pixels );
            _source = image;
        }

        if ( _left.Length != width )
        {
            _left = new int[width];
            _right = new int[width];
            _weights = new int[width];
        }
    }

    private void MapColumns( SKRect source, int width )
    {
        var step = source.Width / width;
        var sourceWidth = _pixels.Width;
        _firstColumn = width;
        _lastColumn = 0;
        for ( var x = 0; x < width; x++ )
        {
            var sample = source.Left + (x + 0.5f) * step;
            if ( sample < 0 || sample >= sourceWidth )
            {
                _left[x] = -1;

                continue;
            }

            var coordinate = sample - 0.5f;
            var left = ( int ) MathF.Floor( coordinate );
            _left[x] = Math.Clamp( left, 0, sourceWidth - 1 );
            _right[x] = Math.Clamp( left + 1, 0, sourceWidth - 1 );
            _weights[x] = ( int ) MathF.Round( (coordinate - left) * WeightScale );
            _firstColumn = Math.Min( _firstColumn, x );
            _lastColumn = x + 1;
        }
    }

    private void SampleRows( SKBitmap target, SKRect source, SKPixmap? opening )
    {
        var pixels = _pixels;
        var sourceBytes = pixels.GetPixelSpan( );
        var targetBytes = target.GetPixelSpan( );
        var maskBytes = opening is null ? ReadOnlySpan<byte>.Empty : opening.GetPixelSpan( );
        var width = target.Width;
        var height = target.Height;
        var sourceWidth = pixels.Width;
        var sourceHeight = pixels.Height;
        var sourceStride = pixels.RowBytes;
        var targetStride = target.RowBytes;
        var maskStride = opening?.RowBytes ?? 0;
        var step = source.Height / height;
        var swap = pixels.ColorType != target.ColorType;
        var rowBytes = width * sizeof( uint );
        var sourceRowBytes = sourceWidth * sizeof( uint );
        for ( var y = 0; y < height; y++ )
        {
            var row = MemoryMarshal.Cast<byte, uint>( targetBytes.Slice( y * targetStride, rowBytes ) );
            var sample = source.Top + (y + 0.5f) * step;
            if ( sample < 0 || sample >= sourceHeight )
            {
                row.Clear( );

                continue;
            }

            var coordinate = sample - 0.5f;
            var top = ( int ) MathF.Floor( coordinate );
            var weight = ( int ) MathF.Round( (coordinate - top) * WeightScale );
            var topRow = Math.Clamp( top, 0, sourceHeight - 1 );
            var bottomRow = Math.Clamp( top + 1, 0, sourceHeight - 1 );
            var above = MemoryMarshal.Cast<byte, uint>( sourceBytes.Slice( topRow * sourceStride, sourceRowBytes ) );
            var below = MemoryMarshal.Cast<byte, uint>( sourceBytes.Slice( bottomRow * sourceStride, sourceRowBytes ) );
            var mask = ReadOnlySpan<uint>.Empty;
            if ( opening is not null )
            {
                mask = MemoryMarshal.Cast<byte, uint>( maskBytes.Slice( y * maskStride, rowBytes ) );
            }

            SampleRow( row, above, below, mask, weight, swap );
        }
    }

    private void SampleRow( Span<uint> output, ReadOnlySpan<uint> above, ReadOnlySpan<uint> below, ReadOnlySpan<uint> mask, int weight, bool swap )
    {
        if ( _firstColumn >= _lastColumn )
        {
            output.Clear( );

            return;
        }

        output[.._firstColumn].Clear( );
        output[_lastColumn..].Clear( );
        var first = SampleVectors( output, above, below, mask, weight, swap );
        VectorWork.AddSpotlightPixels( first - _firstColumn );
        for ( var x = first; x < _lastColumn; x++ )
        {
            var alpha = mask.IsEmpty ? byte.MaxValue : mask[x] >> AlphaShiftBits;
            if ( alpha == 0 )
            {
                output[x] = 0;

                continue;
            }

            var a = above[_left[x]];
            var b = above[_right[x]];
            var c = below[_left[x]];
            var d = below[_right[x]];
            var pixel = a;
            if ( a != b || a != c || a != d )
            {
                pixel = Interpolate( Interpolate( a, b, _weights[x] ), Interpolate( c, d, _weights[x] ), weight );
            }

            pixel = ApplyOpening( pixel, alpha );
            output[x] = swap ? SwapRedBlue( pixel ) : pixel;
        }
    }

    [MethodImpl( MethodImplOptions.AggressiveInlining )]
    private static uint Interpolate( uint left, uint right, int weight )
    {
        var first = ( uint ) (WeightScale - weight);
        var second = ( uint ) weight;
        var even = ((left & AlternatingChannels) * first + (right & AlternatingChannels) * second + RoundingChannels) >> WeightFractionBits;
        var oddLeft = (left >> ChannelBits) & AlternatingChannels;
        var oddRight = (right >> ChannelBits) & AlternatingChannels;
        var odd = (oddLeft * first + oddRight * second + RoundingChannels) >> WeightFractionBits;

        return (even & AlternatingChannels) | ((odd & AlternatingChannels) << ChannelBits);
    }

    private static uint SwapRedBlue( uint pixel ) =>
        (pixel & AlphaGreenChannels) | ((pixel & byte.MaxValue) << RedBlueShiftBits) | ((pixel >> RedBlueShiftBits) & byte.MaxValue);

    [MethodImpl( MethodImplOptions.AggressiveInlining )]
    private static uint ApplyOpening( uint pixel, uint alpha )
    {
        if ( alpha == byte.MaxValue )
        {
            return pixel;
        }

        var even = (pixel & AlternatingChannels) * alpha + RoundingChannels;
        var odd = ((pixel >> ChannelBits) & AlternatingChannels) * alpha + RoundingChannels;
        even = ((even + ((even >> ChannelBits) & AlternatingChannels)) >> ChannelBits) & AlternatingChannels;
        odd = ((odd + ((odd >> ChannelBits) & AlternatingChannels)) >> ChannelBits) & AlternatingChannels;

        return even | (odd << ChannelBits);
    }

    public void Dispose( ) => _pixels.Dispose( );
}
