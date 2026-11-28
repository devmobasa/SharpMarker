using SharpMarker.Config;
using SharpMarker.Domain;

namespace SharpMarker.Interaction.Presentation;

/// <summary>The shared geometry and appearance of overlay chips and click rings, including Settings samples.</summary>
public static class PresentationGeometry
{
    private const float ChipHorizontalPadding = 18;

    private const float MaximumChipWidth = 240;

    private const float MinimumChipHeight = 30;

    private const float ChipVerticalPadding = 10;

    private const float ChipLineHeightRatio = 1.5f;

    private const float InitialRadiusFraction = .25f;

    private const float RadiusGrowthFraction = .75f;

    public static float HudChipWidth( float textWidth ) => MathF.Min( MaximumChipWidth, MathF.Ceiling( textWidth ) + ChipHorizontalPadding );

    public static float HudChipHeight( float fontSize ) =>
        MathF.Max( MinimumChipHeight, MathF.Ceiling( fontSize * ChipLineHeightRatio ) + ChipVerticalPadding );

    public static PresentationVisual ClickRing( ClickHighlightConfig settings, Point2 position, double elapsedMs, Rgba pen )
    {
        var progress = Math.Clamp( ( float ) elapsedMs / settings.DurationMs, 0, 1 );
        var radius = settings.Radius * (InitialRadiusFraction + RadiusGrowthFraction * progress);

        return new( PresentationKind.Click, position, radius, 1 - progress )
        {
            ClickFill = ClickColor( settings.FillColor, settings.UsePenColor, pen ),
            ClickOutline = ClickColor( settings.OutlineColor, settings.UsePenColor, pen ),
            ClickOutlineThickness = settings.OutlineThickness
        };
    }

    private static Rgba ClickColor( string hex, bool usePen, Rgba pen )
    {
        Rgba.TryParseHex( hex, out var configured );

        return usePen ? pen with { A = configured.A } : configured;
    }
}
