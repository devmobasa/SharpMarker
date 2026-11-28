using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace SharpMarker.Rendering;

/// <summary>
/// Four columns at a time with portable 128-bit vectors, which the shipped Native AOT baseline (x86-64-v2) and ARM64 both accelerate.
/// The arithmetic is the scalar sampler's, lane for lane, so the results are identical.
/// </summary>
internal sealed partial class SpotlightSampler
{
    private unsafe int SampleVectors( uint* output, uint* above, uint* below, uint* mask, int weight, bool swap )
    {
        var x = _firstColumn;
        if ( !Vector128.IsHardwareAccelerated )
        {
            return x;
        }

        ref var left = ref MemoryMarshal.GetArrayDataReference( _left );
        ref var right = ref MemoryMarshal.GetArrayDataReference( _right );

        var vertical = Vector128.Create( ( uint ) weight );
        for ( ; x + Vector128<uint>.Count <= _lastColumn; x += Vector128<uint>.Count )
        {
            var alpha = OpeningAlpha( mask, x );
            if ( Vector128.EqualsAll( alpha, Vector128<uint>.Zero ) )
            {
                Vector128<uint>.Zero.Store( output + x );

                continue;
            }

            var a = Columns( above, ref left, x );
            var b = Columns( above, ref right, x );
            var c = Columns( below, ref left, x );
            var d = Columns( below, ref right, x );
            var pixel = a;
            if ( !IsUniform( a, b, c, d ) )
            {
                var horizontal = Vector128.LoadUnsafe( ref _weights[x] ).AsUInt32( );
                var upper = InterpolateVector( a, b, horizontal );
                var lower = InterpolateVector( c, d, horizontal );
                pixel = InterpolateVector( upper, lower, vertical );
            }

            pixel = ApplyOpeningVector( pixel, alpha );
            if ( swap )
            {
                pixel = SwapRedBlueVector( pixel );
            }

            pixel.Store( output + x );
        }

        return x;
    }

    /// <summary>Whether all four neighbours agree in every lane, so interpolating would give them back unchanged.</summary>
    [MethodImpl( MethodImplOptions.AggressiveInlining )]
    private static bool IsUniform( Vector128<uint> a, Vector128<uint> b, Vector128<uint> c, Vector128<uint> d )
    {
        return Vector128.EqualsAll( a, b ) && Vector128.EqualsAll( a, c ) && Vector128.EqualsAll( a, d );
    }

    /// <summary>The source pixels at four mapped columns of one row.</summary>
    [MethodImpl( MethodImplOptions.AggressiveInlining )]
    private static unsafe Vector128<uint> Columns( uint* row, ref int map, int x )
    {
        var first = row[Unsafe.Add( ref map, x )];
        var second = row[Unsafe.Add( ref map, x + 1 )];
        var third = row[Unsafe.Add( ref map, x + 2 )];
        var fourth = row[Unsafe.Add( ref map, x + 3 )];

        return Vector128.Create( first, second, third, fourth );
    }

    [MethodImpl( MethodImplOptions.AggressiveInlining )]
    private static unsafe Vector128<uint> OpeningAlpha( uint* mask, int x )
    {
        if ( mask is null )
        {
            return Vector128.Create( ( uint ) byte.MaxValue );
        }

        return Vector128.Load( mask + x ) >>> AlphaShiftBits;
    }

    [MethodImpl( MethodImplOptions.AggressiveInlining )]
    private static Vector128<uint> InterpolateVector( Vector128<uint> left, Vector128<uint> right, Vector128<uint> weight )
    {
        var first = Vector128.Create( ( uint ) WeightScale ) - weight;
        var channels = Vector128.Create( AlternatingChannels );
        var even = InterpolateChannels( left & channels, right & channels, first, weight );
        var odd = InterpolateChannels( (left >>> ChannelBits) & channels, (right >>> ChannelBits) & channels, first, weight );

        return (even & channels) | ((odd & channels) << ChannelBits);
    }

    [MethodImpl( MethodImplOptions.AggressiveInlining )]
    private static Vector128<uint> InterpolateChannels( Vector128<uint> left, Vector128<uint> right, Vector128<uint> first, Vector128<uint> second )
    {
        var mixed = left * first + right * second;

        return (mixed + Vector128.Create( RoundingChannels )) >>> WeightFractionBits;
    }

    [MethodImpl( MethodImplOptions.AggressiveInlining )]
    private static Vector128<uint> ApplyOpeningVector( Vector128<uint> pixel, Vector128<uint> alpha )
    {
        if ( Vector128.EqualsAll( alpha, Vector128.Create( ( uint ) byte.MaxValue ) ) )
        {
            return pixel;
        }

        var channels = Vector128.Create( AlternatingChannels );
        var even = ScaleChannels( pixel & channels, alpha );
        var odd = ScaleChannels( (pixel >>> ChannelBits) & channels, alpha );

        return even | (odd << ChannelBits);
    }

    [MethodImpl( MethodImplOptions.AggressiveInlining )]
    private static Vector128<uint> ScaleChannels( Vector128<uint> color, Vector128<uint> alpha )
    {
        var channels = Vector128.Create( AlternatingChannels );
        var mixed = color * alpha + Vector128.Create( RoundingChannels );
        var corrected = mixed + ((mixed >>> ChannelBits) & channels);

        return (corrected >>> ChannelBits) & channels;
    }

    [MethodImpl( MethodImplOptions.AggressiveInlining )]
    private static Vector128<uint> SwapRedBlueVector( Vector128<uint> pixel )
    {
        var low = Vector128.Create( ( uint ) byte.MaxValue );
        var red = (pixel & low) << RedBlueShiftBits;
        var blue = (pixel >>> RedBlueShiftBits) & low;

        return (pixel & Vector128.Create( AlphaGreenChannels )) | red | blue;
    }
}
