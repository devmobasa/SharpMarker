using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using System.Text.Json.Serialization;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Rendering;
using SkiaSharp;

namespace SharpMarker.Services.Capture;

internal sealed record CaptureBundleMark( int Number, string Kind, BundleBounds Fractions, BundleBounds Pixels, string Color, string? Text,
    int? Callout, int? ArrowLabel, int? ArrowTarget, int? ArrowStartTarget );

internal readonly record struct BundleBounds( float Left, float Top, float Right, float Bottom )
{
    internal BundleBounds Divide( float width, float height ) => new( Left / width, Top / height, Right / width, Bottom / height );
}

internal sealed record CaptureBundleManifest( CaptureBundleMark[] Marks )
{
    private const int Version = 1;

    public int FormatVersion => Version;
}

[JsonSourceGenerationOptions( PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull )]
[JsonSerializable( typeof( CaptureBundleManifest ) )]
internal sealed partial class CaptureBundleJson : JsonSerializerContext;

internal static class CaptureBundleMarks
{
    private const float NumberFontPixels = 13;

    private const float NumberPaddingPixels = 3;

    internal static CaptureBundleMark[] Read( Scene scene, Document document, Viewport view, RasterPixels desktop, PixelCrop crop,
        ImmutableArray<ShapeId> drawingOrder, CancellationToken stop )
    {
        using var layout = new SkiaTextLayoutEngine( );
        var kinds = KindCatalog.Create( );
        var context = new ShapeContext( layout, id => document.Assets.GetValueOrDefault( id ) );
        var visible = new List<(Shape Shape, BundleBounds Pixels)>( );
        var numbers = new Dictionary<ShapeId, int>( );
        var sx = desktop.Width / view.Size.Width;
        var sy = desktop.Height / view.Size.Height;
        var image = new Rect2( 0, 0, crop.Width, crop.Height );

        foreach ( var shape in InDrawingOrder( scene.Shapes, drawingOrder ) )
        {
            stop.ThrowIfCancellationRequested( );

            var bounds = view.ToScreen( kinds.WorldBounds( shape, context ) );
            var pixels = new Rect2( bounds.Left * sx - crop.Left, bounds.Top * sy - crop.Top, bounds.Right * sx - crop.Left, bounds.Bottom * sy - crop.Top );
            if ( pixels.Intersect( image ) is { Width: > 0, Height: > 0 } part )
            {
                visible.Add( (shape, new( part.Left, part.Top, part.Right, part.Bottom )) );
                numbers.Add( shape.Id, visible.Count );
            }
        }

        return [.. visible.Select( item => Describe( item.Shape, item.Pixels, crop, kinds, numbers ) )];
    }

    private static IEnumerable<Shape> InDrawingOrder( ImmutableArray<Shape> shapes, ImmutableArray<ShapeId> drawingOrder )
    {
        if ( drawingOrder.IsDefaultOrEmpty )
        {
            return shapes;
        }

        var positions = new Dictionary<ShapeId, int>( drawingOrder.Length );
        for ( var index = 0; index < drawingOrder.Length; index++ )
        {
            positions.TryAdd( drawingOrder[index], index );
        }

        return shapes.OrderBy( shape => positions.GetValueOrDefault( shape.Id, int.MaxValue ) );
    }

    private static CaptureBundleMark Describe( Shape shape, BundleBounds pixels, PixelCrop crop, ShapeKindRegistry kinds, Dictionary<ShapeId, int> numbers )
    {
        var details = CaptureMarkDetails.For( shape );
        var target = NumberOf( numbers, details.ArrowTarget );
        var otherTarget = NumberOf( numbers, details.ArrowStartTarget );

        return new( numbers[shape.Id], kinds.For( shape ).TypeName, pixels.Divide( crop.Width, crop.Height ), pixels, shape.Style.Stroke.ToHex( ),
            details.Text, details.Callout, details.ArrowLabel, target, otherTarget );
    }

    private static int? NumberOf( Dictionary<ShapeId, int> numbers, ShapeId? shape ) =>
        shape is { } id && numbers.TryGetValue( id, out var number ) ? number : null;

    internal static string Summary( string question, CaptureBundleMark[] marks, CaptureText text )
    {
        var summary = new StringBuilder( Inline( question ) );
        summary.Append( '\n' ).Append( '\n' ).Append( text.BundleReadingGuide ).Append( '\n' ).Append( '\n' );
        foreach ( var mark in marks )
        {
            summary.Append( CultureInfo.InvariantCulture, $"- #{mark.Number} {mark.Kind} ({mark.Fractions.Left:0.00}, {mark.Fractions.Top:0.00})" );
            AppendDetails( summary, mark );
            summary.Append( '\n' );
        }

        return summary.ToString( );
    }

    private static void AppendDetails( StringBuilder summary, CaptureBundleMark mark )
    {
        if ( mark.Text is { } text )
        {
            summary.Append( CultureInfo.InvariantCulture, $" \"{Inline( text )}\"" );
        }

        if ( mark.Callout is { } callout )
        {
            summary.Append( CultureInfo.InvariantCulture, $" ({callout})" );
        }

        if ( mark.ArrowTarget is { } target )
        {
            summary.Append( CultureInfo.InvariantCulture, $" → #{target}" );
        }

        if ( mark.ArrowStartTarget is { } other )
        {
            summary.Append( CultureInfo.InvariantCulture, $" ← #{other}" );
        }
    }

    private static string Inline( string text ) => MarkdownHeading.Escape( text.ReplaceLineEndings( " " ) );

    internal static byte[] NumberedImage( byte[] png, CaptureBundleMark[] marks, CancellationToken stop )
    {
        if ( marks.Length == 0 )
        {
            return png;
        }

        using var bitmap = SKBitmap.Decode( png );
        using var canvas = new SKCanvas( bitmap );
        using var font = new SKFont( SKTypeface.Default, NumberFontPixels );
        using var ink = new SKPaint { Color = SKColors.White, IsAntialias = true };
        using var paper = new SKPaint { Color = SKColors.Black, IsAntialias = true };
        var occupied = new List<Rect2>( marks.Length );
        var height = NumberFontPixels + NumberPaddingPixels * 2;
        foreach ( var mark in marks )
        {
            stop.ThrowIfCancellationRequested( );

            var label = mark.Number.ToString( CultureInfo.InvariantCulture );
            var width = font.MeasureText( label ) + NumberPaddingPixels * 2;
            var maxLeft = Math.Max( 0, bitmap.Width - width );
            var maxTop = Math.Max( 0, bitmap.Height - height );
            var x = Math.Clamp( mark.Pixels.Left, 0, maxLeft );
            var y = Math.Clamp( mark.Pixels.Top - height, 0, maxTop );
            var bounds = PlaceBadge( new( x, y, x + width, y + height ), maxLeft, maxTop, occupied );

            occupied.Add( bounds );
            canvas.DrawRect( bounds.Left, bounds.Top, width, height, paper );
            canvas.DrawText( label, bounds.Left + NumberPaddingPixels, bounds.Top + NumberFontPixels, SKTextAlign.Left, font, ink );
        }

        using var encoded = bitmap.Encode( SKEncodedImageFormat.Png, 100 );

        return encoded.ToArray( );
    }

    private static Rect2 PlaceBadge( Rect2 preferred, float maxLeft, float maxTop, List<Rect2> occupied )
    {
        if ( !OverlapsBadge( preferred, occupied ) )
        {
            return preferred;
        }

        var size = new Size2( preferred.Width, preferred.Height );
        var below = FreeBadgeInColumn( preferred.Left, preferred.Bottom, maxTop, size, occupied );
        if ( below is { } nearby )
        {
            return nearby;
        }

        for ( var left = 0f; left <= maxLeft; left += size.Width )
        {
            if ( FreeBadgeInColumn( left, 0, maxTop, size, occupied ) is { } free )
            {
                return free;
            }
        }

        return preferred;
    }

    private static Rect2? FreeBadgeInColumn( float left, float firstTop, float maxTop, Size2 size, List<Rect2> occupied )
    {
        for ( var top = firstTop; top <= maxTop; top += size.Height )
        {
            var candidate = new Rect2( left, top, left + size.Width, top + size.Height );
            if ( !OverlapsBadge( candidate, occupied ) )
            {
                return candidate;
            }
        }

        return null;
    }

    private static bool OverlapsBadge( Rect2 candidate, List<Rect2> occupied )
    {
        foreach ( var badge in occupied )
        {
            if ( candidate.Intersect( badge ) is { Width: > 0, Height: > 0 } )
            {
                return true;
            }
        }

        return false;
    }
}
