using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using System.Text.Json.Serialization;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Rendering;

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

internal static partial class CaptureBundleMarks
{
    internal static CaptureBundleMark[] Read( Scene scene, Document document, Viewport view, Affine2 toPixels, PixelCrop crop,
        ImmutableArray<ShapeId> drawingOrder, CancellationToken stop, bool hideObscuredDetails )
    {
        using var layout = new SkiaTextLayoutEngine( );
        var kinds = KindCatalog.Create( );
        var context = new ShapeContext( layout, id => document.Assets.GetValueOrDefault( id ) );
        var visible = new List<(Shape Shape, Rect2 Pixels, bool Clipped)>( );
        var redactions = new List<Rect2>( );
        var numbers = new Dictionary<ShapeId, int>( );
        var image = new Rect2( 0, 0, crop.Width, crop.Height );
        var cropOffset = new Vector2( -crop.Left, -crop.Top );

        foreach ( var shape in InDrawingOrder( scene.Shapes, drawingOrder ) )
        {
            stop.ThrowIfCancellationRequested( );

            var bounds = view.ToScreen( kinds.WorldBounds( shape, context ) );
            var pixels = toPixels.Transform( bounds ).Translate( cropOffset );
            if ( pixels.Intersect( image ) is { Width: > 0, Height: > 0 } part )
            {
                visible.Add( (shape, part, hideObscuredDetails && !image.Encloses( pixels )) );
                numbers.Add( shape.Id, visible.Count );
                if ( hideObscuredDetails && RedactionKind.Hides( shape ) )
                {
                    redactions.Add( part );
                }
            }
        }

        return [.. visible.Select( item => Describe( item.Shape, item.Pixels, crop, kinds, numbers, item.Clipped || OverlapsAny( item.Pixels, redactions ) ) )];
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

    private static CaptureBundleMark Describe( Shape shape, Rect2 pixels, PixelCrop crop, ShapeKindRegistry kinds,
        Dictionary<ShapeId, int> numbers, bool hideDetails )
    {
        var details = CaptureMarkDetails.For( shape );
        if ( hideDetails )
        {
            details = details with { Text = null, Callout = null, ArrowLabel = null };
        }

        var target = NumberOf( numbers, details.ArrowTarget );
        var otherTarget = NumberOf( numbers, details.ArrowStartTarget );
        var bounds = new BundleBounds( pixels.Left, pixels.Top, pixels.Right, pixels.Bottom );

        return new( numbers[shape.Id], kinds.For( shape ).TypeName, bounds.Divide( crop.Width, crop.Height ), bounds, shape.Style.Stroke.ToHex( ),
            details.Text, details.Callout, details.ArrowLabel, target, otherTarget );
    }

    private static int? NumberOf( Dictionary<ShapeId, int> numbers, ShapeId? shape ) =>
        shape is { } id && numbers.TryGetValue( id, out var number ) ? number : null;

    internal static string Summary( string question, CaptureBundleMark[] marks, string guide )
    {
        var summary = new StringBuilder( Inline( question ) );
        summary.Append( '\n' ).Append( '\n' ).Append( guide ).Append( '\n' ).Append( '\n' );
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

    private static bool OverlapsAny( Rect2 candidate, List<Rect2> rectangles )
    {
        foreach ( var rectangle in rectangles )
        {
            if ( Overlaps( candidate, rectangle ) )
            {
                return true;
            }
        }

        return false;
    }
}
