using System.Text.Json;
using SharpMarker.Domain;

namespace SharpMarker.Services.Capture;

/// <summary>Decodes compositor window geometry in logical desktop coordinates; callers choose any area limit.</summary>
internal static class WindowGeometry
{
    internal static Rect2? Hyprland( JsonElement window, long maximumArea = long.MaxValue ) =>
        window.ValueKind == JsonValueKind.Object &&
        window.TryGetProperty( LocalNames.At, out var at ) &&
        window.TryGetProperty( LocalNames.Size, out var size ) &&
        Pair( at ) is { } origin &&
        Pair( size ) is { } extent
            ? Rectangle( origin.First, origin.Second, extent.First, extent.Second, maximumArea )
            : null;

    internal static Rect2? Sway( JsonElement window, long maximumArea = long.MaxValue ) =>
        window.ValueKind == JsonValueKind.Object &&
        window.TryGetProperty( LocalNames.Rect, out var rect ) &&
        Number( rect, "x" ) is { } x &&
        Number( rect, "y" ) is { } y &&
        Number( rect, "width" ) is { } width &&
        Number( rect, "height" ) is { } height
            ? Rectangle( x, y, width, height, maximumArea )
            : null;

    private static Rect2? Rectangle( int x, int y, int width, int height, long maximumArea )
    {
        if ( width <= 0 || height <= 0 || ( long ) width * height > maximumArea )
        {
            return null;
        }

        // Add before converting to floating-point bounds, without overflowing compositor integer coordinates.
        var bounds = new Rect2( x, y, ( long ) x + width, ( long ) y + height );

        return bounds.IsEmpty ? null : bounds;
    }

    private static (int First, int Second)? Pair( JsonElement value ) =>
        value.ValueKind == JsonValueKind.Array &&
        value.GetArrayLength( ) == 2 &&
        value[0].ValueKind == JsonValueKind.Number &&
        value[1].ValueKind == JsonValueKind.Number &&
        value[0]
            .TryGetInt32( out var first ) &&
        value[1]
            .TryGetInt32( out var second )
            ? (first, second)
            : null;

    private static int? Number( JsonElement node, string name ) =>
        node.ValueKind == JsonValueKind.Object &&
        node.TryGetProperty( name, out var value ) &&
        value.ValueKind == JsonValueKind.Number &&
        value.TryGetInt32( out var number )
            ? number
            : null;
}

file static class LocalNames
{
    internal const string At = "at";

    internal const string Rect = "rect";

    internal const string Size = "size";
}
