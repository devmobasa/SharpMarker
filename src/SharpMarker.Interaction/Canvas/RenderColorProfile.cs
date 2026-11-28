using System.Collections.Frozen;
using SharpMarker.Config;

namespace SharpMarker.Interaction.Canvas;

/// <summary>A compiled, immutable mapping shared by frames and export snapshots. A repeated source uses its last mapping.</summary>
public sealed class RenderColorProfile
{
    private const uint RgbMask = 0x00ffffff;

    private const int AlphaShift = 24;

    private const int RedShift = 16;

    private const int GreenShift = 8;

    private readonly FrozenDictionary<uint, uint> _mappings;

    public RenderColorProfile( RenderProfileConfig config )
    {
        var mappings = new Dictionary<uint, uint>( );
        foreach ( var mapping in config.Mappings )
        {
            if ( RenderProfileNames.TryRgb( mapping.From, out var from ) && RenderProfileNames.TryRgb( mapping.To, out var to ) )
            {
                mappings[from] = to;
            }
        }

        _mappings = mappings.ToFrozenDictionary( );
    }

    public bool IsEmpty => _mappings.Count == 0;

    /// <summary>Map premultiplied ARGB, preserving alpha. Transparent pixels and unmatched RGB values stay byte-for-byte unchanged.</summary>
    public uint Remap( uint pixel )
    {
        var alpha = pixel >> AlphaShift;
        if ( alpha == 0 )
        {
            return pixel;
        }

        var rgb = pixel & RgbMask;
        if ( alpha != byte.MaxValue )
        {
            rgb = UnpremultipliedRgb( rgb, alpha );
        }

        if ( !_mappings.TryGetValue( rgb, out var mapped ) )
        {
            return pixel;
        }

        return PremultipliedPixel( mapped, alpha );
    }

    private static uint UnpremultipliedRgb( uint rgb, uint alpha )
    {
        var red = Unpremultiply( rgb >> RedShift, alpha );
        var green = Unpremultiply( rgb >> GreenShift, alpha );
        var blue = Unpremultiply( rgb, alpha );

        return red << RedShift | green << GreenShift | blue;
    }

    private static uint PremultipliedPixel( uint rgb, uint alpha )
    {
        var red = Premultiply( rgb >> RedShift, alpha );
        var green = Premultiply( rgb >> GreenShift, alpha );
        var blue = Premultiply( rgb, alpha );

        return alpha << AlphaShift | red << RedShift | green << GreenShift | blue;
    }

    private static uint Unpremultiply( uint component, uint alpha ) =>
        Math.Min( byte.MaxValue, ((component & byte.MaxValue) * byte.MaxValue + alpha / 2) / alpha );

    private static uint Premultiply( uint component, uint alpha ) => ((component & byte.MaxValue) * alpha + byte.MaxValue / 2) / byte.MaxValue;
}
