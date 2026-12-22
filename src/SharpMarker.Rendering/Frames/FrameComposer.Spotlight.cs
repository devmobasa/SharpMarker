using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Rendering.Painters;
using SkiaSharp;

namespace SharpMarker.Rendering;

public sealed partial class FrameComposer
{
    private bool HasMagnifiedSpotlight( ImmutableArray<DisplayNode> nodes, Viewport viewport )
    {
        if ( !IsSpotlightSourceAvailable( _background, viewport ) )
        {
            return false;
        }

        foreach ( var node in nodes )
        {
            if ( node.Payload is PresentationVisual { Kind: PresentationKind.Spotlight, Magnification: > 1 } )
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Keep exposed pixels in the retained source when a loupe can sample them, using the existing spare-raster rebase.</summary>
    private static bool ShouldRebaseSpotlightView( DamageRegions exposure, SKBitmap target, bool repainted, bool magnified ) =>
        !repainted && exposure.Bounds is not null && (magnified || exposure.Area >= target.Width * ( double ) target.Height / 16);

    private void PaintMagnifier( SKCanvas canvas, DisplayNode node, Viewport viewport, float scale,
        Viewport? rasterViewport, (float X, float Y) shift )
    {
        if ( node.Payload is not PresentationVisual { Kind: PresentationKind.Spotlight } spotlight ||
             !IsSpotlightSourceAvailable( _chrome.Shown, viewport ) || _raster.Image is not { } pixels )
        {
            return;
        }

        var transform = SKMatrix.Identity;
        if ( rasterViewport is not null )
        {
            var (ratio, left, top, _) = Composed( viewport, scale, rasterViewport, shift );
            transform = SKMatrix.CreateScaleTranslation( ratio, ratio, left, top );
        }

        var opaque = IsMagnifierSourceOpaque( viewport, rasterViewport, spotlight.Position );
        _spotlightMagnifier.Paint( canvas, pixels, spotlight, scale, transform, opaque );
    }

    private bool IsSpotlightSourceAvailable( Backdrop backdrop, Viewport viewport )
    {
        if ( backdrop.Color is not null )
        {
            return true;
        }

        var asset = backdrop.Picture?.Asset ?? viewport.Frozen?.Asset;

        return asset is { } source && !_backdrop.IsPending( source );
    }

    private bool IsMagnifierSourceOpaque( Viewport viewport, Viewport? rasterViewport, Point2 pointer )
    {
        if ( rasterViewport is not null || !new Rect2( 0, 0, viewport.Size.Width, viewport.Size.Height ).Contains( pointer ) )
        {
            return false;
        }

        if ( _chrome.Shown.Color is { A: byte.MaxValue } )
        {
            return true;
        }

        // Frozen desktops have a black underlay once their source has arrived, even when the capture itself has alpha.
        return _chrome.Shown.IsLive && viewport.Frozen is { } frozen && !_backdrop.IsPending( frozen.Asset );
    }

    /// <summary>A changed source pixel can move anywhere in the opening. Recompose that opening, including its feather, as one unit.</summary>
    private static bool ExpandMagnifiedOpening( DamageRegions damage, PresentationVisual spotlight, float scale )
    {
        var radius = spotlight.Radius + 3 / scale;
        var point = spotlight.Position;
        var bounds = ShapePainter.DeviceRect( new( point.X - radius, point.Y - radius, point.X + radius, point.Y + radius ), scale );

        return damage.Overlaps( bounds ) && damage.Add( bounds );
    }
}
