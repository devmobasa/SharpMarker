using System.Collections.Immutable;

namespace SharpMarker.Domain;

/// <summary>The boards a balanced palette is made to read on.</summary>
public enum BoardTone
{
    /// <summary>Light boards, such as the whiteboard: darker ink.</summary>
    Light,

    /// <summary>Dark boards, such as the blackboard: lighter ink.</summary>
    Dark,

    /// <summary>Both: ink of middle lightness, which reads on the whiteboard and the blackboard alike.</summary>
    Both
}

/// <summary>
/// A palette of evenly spaced hues at one OKLab lightness, so no colour looks lighter or heavier than the others. Each asks for the same
/// vivid chroma and gives up only as much as sRGB needs at its hue.
/// </summary>
public static class BalancedPalette
{
    public const int MinimumCount = 6;

    public const int MaximumCount = 12;

    public const int DefaultCount = 8;

    /// <summary>The lightness of ink for light boards, as dark as a marker's.</summary>
    public const double LightBoardLightness = 0.5;

    /// <summary>The lightness of ink for dark boards, like chalk.</summary>
    public const double DarkBoardLightness = 0.8;

    /// <summary>The lightness of ink for both, about midway between the whiteboard's and the blackboard's.</summary>
    public const double BothBoardsLightness = 0.6;

    /// <summary>The chroma every colour asks for: vivid, and more than sRGB shows at some hues, which then give up only what they must.</summary>
    public const double Chroma = 0.22;

    /// <summary>The first hue: red, so the palette starts where Wayscriber's own does.</summary>
    public const double FirstHue = 25;

    /// <summary><paramref name="count"/> colours, clamped to the allowed range, for boards of this tone.</summary>
    public static ImmutableArray<Rgba> Create( int count, BoardTone tone )
    {
        var colors = Math.Clamp( count, MinimumCount, MaximumCount );
        var lightness = Lightness( tone );
        var step = Oklch.FullTurnDegrees / colors;
        var palette = ImmutableArray.CreateBuilder<Rgba>( colors );
        for ( var index = 0; index < colors; index++ )
        {
            var hue = Oklch.NormalizedHue( FirstHue + index * step );
            palette.Add( new Oklch( lightness, Chroma, hue ).ToRgba( ) );
        }

        return palette.MoveToImmutable( );
    }

    public static double Lightness( BoardTone tone ) => tone switch
    {
        BoardTone.Light => LightBoardLightness,
        BoardTone.Dark => DarkBoardLightness,
        _ => BothBoardsLightness
    };
}
