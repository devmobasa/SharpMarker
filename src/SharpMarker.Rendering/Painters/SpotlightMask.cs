using SharpMarker.Interaction.Presentation;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>The same opening coverage feathers the enlarged pixels and the dim layer.</summary>
internal static class SpotlightMask
{
    internal const float MaximumCachedRadiusPixels = 1022;

    internal const int PaddingPixels = 4;

    internal static SKImage Create( int side, float radius, float feather )
    {
        using var surface = SKSurface.Create( new SKImageInfo( side, side, SKColorType.Bgra8888, SKAlphaType.Premul ) );
        surface.Canvas.Clear( SKColors.Transparent );
        using var paint = new SKPaint { IsAntialias = true, Color = SKColors.White };
        using var gradient = Gradient( side, radius, feather );
        paint.Shader = gradient;
        surface.Canvas.DrawCircle( side / 2f, side / 2f, radius, paint );

        return surface.Snapshot( );
    }

    private static SKShader? Gradient( int side, float radius, float feather )
    {
        if ( feather <= 0 )
        {
            return null;
        }

        return SKShader.CreateRadialGradient( new( side / 2f, side / 2f ), radius,
            [SKColors.White, SKColors.White, SKColors.Transparent], [0, 1 - feather, 1], SKShaderTileMode.Clamp );
    }

    internal static bool CanCache( PresentationVisual visual, float scale ) =>
        visual.Radius * scale <= MaximumCachedRadiusPixels && visual.Radius > 0 && scale > 0;
}
