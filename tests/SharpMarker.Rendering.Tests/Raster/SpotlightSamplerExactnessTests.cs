using System.Runtime.InteropServices;
using CsCheck;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// The sampler's vector columns give exactly what its one-pixel arithmetic gives: 8-bit weights rounded at 0x80, then the opening's alpha.
/// Widths cover whole vectors and every tail length; sampled areas run off each edge of the source.
/// </summary>
public sealed class SpotlightSamplerExactnessTests
{
    private const int WeightScale = 256;

    private const uint AlternatingChannels = 0x00ff00ff;

    private const uint RoundingChannels = 0x00800080;

    private const int SourceWidth = 97;

    private const int SourceHeight = 61;

    public static TheoryData<int, float, float, bool, bool> Cases( )
    {
        var cases = new TheoryData<int, float, float, bool, bool>( );
        foreach ( var width in new[] { 1, 3, 4, 5, 7, 8, 9, 16, 31, 64 } )
        {
            cases.Add( width, 10.25f, 7.5f, false, false );
            cases.Add( width, -6.6f, 40.2f, true, false );
            cases.Add( width, 70.4f, -3.3f, true, true );
            cases.Add( width, 30.9f, 20.1f, false, true );
        }

        return cases;
    }

    [Theory]
    [MemberData( nameof( Cases ) )]
    public void EveryColumnMatchesTheOnePixelArithmetic( int width, float left, float top, bool masked, bool swapped )
    {
        var height = width + 3;
        var order = swapped ? SKColorType.Rgba8888 : SKColorType.Bgra8888;
        using var sourcePixels = Source( order );
        using var source = SKImage.FromBitmap( sourcePixels );
        using var opening = masked ? Opening( width, height ) : null;
        using var openingPixels = opening?.PeekPixels( );
        using var actual = new SKBitmap( width, height, SKColorType.Bgra8888, SKAlphaType.Premul );
        using var sampler = new SpotlightSampler( );
        var sampled = SKRect.Create( left, top, width * 0.45f, height * 0.6f );

        Assert.True( sampler.TrySample( source, actual, sampled, openingPixels ) );

        var expected = Expected( Pixels( sourcePixels ), width, height, sampled, opening is null ? null : Pixels( opening ), swapped );
        Assert.Equal( expected, Pixels( actual ) );
    }

    [Fact]
    public void RandomCropsMasksAndPixelOrdersMatchTheScalarReference( )
    {
        var generator = Gen.Select(
            Gen.Int[1, 64],
            Gen.Int[1, 48],
            Gen.Int[-20, 80],
            Gen.Int[-15, 50],
            Gen.Int[1, 40],
            Gen.Int[1, 30],
            Gen.Bool,
            Gen.Bool );

        generator.Sample( ( width, height, leftQuarter, topQuarter, spanWidth, spanHeight, masked, swapped ) =>
        {
            var order = swapped ? SKColorType.Rgba8888 : SKColorType.Bgra8888;
            using var sourcePixels = Source( order );
            using var source = SKImage.FromBitmap( sourcePixels );
            using var opening = masked ? Opening( width, height ) : null;
            using var openingPixels = opening?.PeekPixels( );
            using var actual = new SKBitmap( width, height, SKColorType.Bgra8888, SKAlphaType.Premul );
            using var sampler = new SpotlightSampler( );
            var sampled = SKRect.Create( leftQuarter * 0.25f, topQuarter * 0.25f, spanWidth * 0.5f, spanHeight * 0.5f );

            Assert.True( sampler.TrySample( source, actual, sampled, openingPixels ) );

            var expected = Expected( Pixels( sourcePixels ), width, height, sampled, opening is null ? null : Pixels( opening ), swapped );
            Assert.Equal( expected, Pixels( actual ) );
        }, iter: 80 );
    }

    [Fact]
    public void PaddedRowStridesMatchUnpaddedReference( )
    {
        const int width = 21;
        const int height = 17;
        const int extraRowBytes = 32;
        using var unpaddedSource = Source( SKColorType.Bgra8888 );
        using var unpaddedOpening = Opening( width, height );
        var sourceRowBytes = SourceWidth * sizeof( uint ) + extraRowBytes;
        var targetRowBytes = width * sizeof( uint ) + extraRowBytes;
        var sourceBuffer = CopyWithStride( unpaddedSource, sourceRowBytes );
        var openingBuffer = CopyWithStride( unpaddedOpening, targetRowBytes );
        var targetBuffer = new byte[targetRowBytes * height];
        var sourcePin = GCHandle.Alloc( sourceBuffer, GCHandleType.Pinned );
        var openingPin = GCHandle.Alloc( openingBuffer, GCHandleType.Pinned );
        var targetPin = GCHandle.Alloc( targetBuffer, GCHandleType.Pinned );
        try
        {
            var sourceInfo = unpaddedSource.Info;
            var targetInfo = new SKImageInfo( width, height, SKColorType.Bgra8888, SKAlphaType.Premul );
            using var source = SKImage.FromPixels( sourceInfo, sourcePin.AddrOfPinnedObject( ), sourceRowBytes );
            using var opening = new SKPixmap( targetInfo, openingPin.AddrOfPinnedObject( ), targetRowBytes );
            using var actual = new SKBitmap( );
            Assert.True( actual.InstallPixels( targetInfo, targetPin.AddrOfPinnedObject( ), targetRowBytes ) );

            using var sampler = new SpotlightSampler( );
            var sampled = SKRect.Create( 8.25f, 5.5f, width * 0.6f, height * 0.75f );

            Assert.True( sampler.TrySample( source, actual, sampled, opening ) );

            var expected = Expected( Pixels( unpaddedSource ), width, height, sampled, Pixels( unpaddedOpening ), swapped: false );
            var actualPixels = new uint[width * height];
            for ( var y = 0; y < height; y++ )
            {
                var row = MemoryMarshal.Cast<byte, uint>( targetBuffer.AsSpan( y * targetRowBytes, width * sizeof( uint ) ) );
                row.CopyTo( actualPixels.AsSpan( y * width, width ) );
            }

            Assert.Equal( expected, actualPixels );
        }
        finally
        {
            targetPin.Free( );
            openingPin.Free( );
            sourcePin.Free( );
        }
    }

    private static byte[] CopyWithStride( SKBitmap bitmap, int rowBytes )
    {
        var buffer = new byte[rowBytes * bitmap.Height];
        var packed = bitmap.GetPixelSpan( );
        var packedRowBytes = bitmap.Width * sizeof( uint );
        for ( var y = 0; y < bitmap.Height; y++ )
        {
            packed
                .Slice( y * bitmap.RowBytes, packedRowBytes )
                .CopyTo( buffer.AsSpan( y * rowBytes, packedRowBytes ) );
        }

        return buffer;
    }

    // A gradient with flat blocks, so both the interpolating and the uniform shortcut run, and alpha below every channel.
    private static SKBitmap Source( SKColorType order )
    {
        var bitmap = new SKBitmap( SourceWidth, SourceHeight, order, SKAlphaType.Premul );
        var pixels = MemoryMarshal.Cast<byte, uint>( bitmap.GetPixelSpan( ) );
        for ( var y = 0; y < SourceHeight; y++ )
        {
            for ( var x = 0; x < SourceWidth; x++ )
            {
                var flat = x / 8 % 3 == 0 && y / 6 % 2 == 0;
                var alpha = ( uint ) (flat ? 255 : 120 + (x * 7 + y * 3) % 136);
                var red = flat ? 40u : ( uint ) (x * 5 % ( int ) alpha);
                var green = flat ? 200u : ( uint ) (y * 9 % ( int ) alpha);
                var blue = flat ? 90u : ( uint ) ((x + y) % ( int ) alpha);
                pixels[y * SourceWidth + x] = alpha << 24 | red << 16 | green << 8 | blue;
            }
        }

        return bitmap;
    }

    // Runs of closed, open and feathered columns, so whole vectors skip, pass through and scale.
    private static SKBitmap Opening( int width, int height )
    {
        var bitmap = new SKBitmap( width, height, SKColorType.Bgra8888, SKAlphaType.Premul );
        var pixels = MemoryMarshal.Cast<byte, uint>( bitmap.GetPixelSpan( ) );
        for ( var y = 0; y < height; y++ )
        {
            for ( var x = 0; x < width; x++ )
            {
                var alpha = ( uint ) ((x / 4 + y) % 3) switch
                {
                    0 => 0u,
                    1 => 255u,
                    _ => ( uint ) (x * 37 + y * 11) % 256
                };

                pixels[y * width + x] = alpha << 24;
            }
        }

        return bitmap;
    }

    private static uint[] Pixels( SKBitmap bitmap ) => MemoryMarshal
        .Cast<byte, uint>( bitmap.GetPixelSpan( ) )
        .ToArray( );

    private static uint[] Expected( uint[] source, int width, int height, SKRect sampled, uint[]? mask, bool swapped )
    {
        var expected = new uint[width * height];
        for ( var y = 0; y < height; y++ )
        {
            var rowSample = sampled.Top + (y + 0.5f) * (sampled.Height / height);
            if ( rowSample < 0 || rowSample >= SourceHeight )
            {
                continue;
            }

            var (above, below, vertical) = Neighbours( rowSample, SourceHeight );
            for ( var x = 0; x < width; x++ )
            {
                var columnSample = sampled.Left + (x + 0.5f) * (sampled.Width / width);
                var alpha = mask is null ? 255u : mask[y * width + x] >> 24;
                if ( columnSample < 0 || columnSample >= SourceWidth || alpha == 0 )
                {
                    continue;
                }

                var (left, right, horizontal) = Neighbours( columnSample, SourceWidth );
                var upper = Interpolate( source[above * SourceWidth + left], source[above * SourceWidth + right], horizontal );
                var lower = Interpolate( source[below * SourceWidth + left], source[below * SourceWidth + right], horizontal );
                var pixel = Scale( Interpolate( upper, lower, vertical ), alpha );
                expected[y * width + x] = swapped ? SwapRedBlue( pixel ) : pixel;
            }
        }

        return expected;
    }

    private static (int First, int Second, int Weight) Neighbours( float sample, int length )
    {
        var coordinate = sample - 0.5f;
        var first = ( int ) MathF.Floor( coordinate );
        var weight = ( int ) MathF.Round( (coordinate - first) * WeightScale );

        return (Math.Clamp( first, 0, length - 1 ), Math.Clamp( first + 1, 0, length - 1 ), weight);
    }

    private static uint Interpolate( uint first, uint second, int weight )
    {
        var keep = ( uint ) (WeightScale - weight);
        var take = ( uint ) weight;
        var even = ((first & AlternatingChannels) * keep + (second & AlternatingChannels) * take + RoundingChannels) >> 8;
        var odd = ((first >> 8 & AlternatingChannels) * keep + (second >> 8 & AlternatingChannels) * take + RoundingChannels) >> 8;

        return (even & AlternatingChannels) | (odd & AlternatingChannels) << 8;
    }

    private static uint Scale( uint pixel, uint alpha )
    {
        if ( alpha == 255 )
        {
            return pixel;
        }

        var even = (pixel & AlternatingChannels) * alpha + RoundingChannels;
        var odd = (pixel >> 8 & AlternatingChannels) * alpha + RoundingChannels;
        even = (even + (even >> 8 & AlternatingChannels)) >> 8 & AlternatingChannels;
        odd = (odd + (odd >> 8 & AlternatingChannels)) >> 8 & AlternatingChannels;

        return even | odd << 8;
    }

    private static uint SwapRedBlue( uint pixel ) => (pixel & 0xff00ff00) | (pixel & 0xff) << 16 | (pixel >> 16 & 0xff);
}
