using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.Globalization;
using SharpMarker.Domain;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed partial class SimplifiedChineseChromeTests
{
    private static readonly ConcurrentDictionary<string, byte> ExportedAuditImages = new( StringComparer.Ordinal );

    private sealed record ChromeAudit(
        SkiaTextLayoutEngine Text, FrameComposer Composer, SKBitmap Target, float Scale, HashSet<string> Errors, string Scenario );

    private static void SaveAudit( ChromeAudit audit, ImmutableArray<DisplayNode> nodes, Viewport viewport, string name, string owner )
    {
        var suffix = audit.Scale.ToString( "0.###", CultureInfo.InvariantCulture );
        var size = FormattableString.Invariant( $"{viewport.Size.Width}x{viewport.Size.Height}" );
        var fileName = audit.Scenario + "-" + name + "-" + size + "-" + suffix + ".png";
        Assert.True( ExportedAuditImages.TryAdd( fileName, 0 ), "Duplicate audit export: " + fileName );

        if ( Environment.GetEnvironmentVariable( "WAYSCRIBER_SCREENSHOT_OUTPUT" ) is not { } folder )
        {
            return;
        }

        audit.Composer.Render( audit.Target, nodes, viewport, audit.Scale, forceFull: true );
        using var crop = Crop( audit.Target, nodes, owner, audit.Scale );
        Directory.CreateDirectory( folder );
        using var encoded = crop.Encode( SKEncodedImageFormat.Png, 100 );
        File.WriteAllBytes( Path.Combine( folder, fileName ), encoded.ToArray( ) );
    }

    private static SKBitmap Crop( SKBitmap target, ImmutableArray<DisplayNode> nodes, string owner, float scale )
    {
        var bounds = nodes
            .Where( node => node.Payload is not VeilVisual && node.Key.Owner.StartsWith( owner, StringComparison.Ordinal ) )
            .Select( node => node.Bounds )
            .ToArray( );
        Assert.NotEmpty( bounds );
        var union = bounds.Aggregate( ( left, right ) => left.Union( right ) );
        var area = SKRectI.Round( new SKRect( union.Left * scale, union.Top * scale, union.Right * scale, union.Bottom * scale ) );
        area.Inflate( LocalImages.PaddingPixels, LocalImages.PaddingPixels );
        area.Intersect( new( 0, 0, target.Width, target.Height ) );
        using var subset = new SKBitmap( );
        Assert.True( target.ExtractSubset( subset, area ) );
        var crop = subset.Copy( );
        Assert.Equal( crop.Width * crop.BytesPerPixel, crop.RowBytes );

        return crop;
    }

    private static class LocalImages
    {
        internal const int PaddingPixels = 4;

        internal const string AssignedScenario = "assigned";

        internal const string CatalogueScenario = "catalogue";

        internal const string ToolbarScenario = "toolbar-layouts";

        internal const string NavigationScenario = "navigation";
    }
}
