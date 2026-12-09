using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using System.Text.Json.Serialization;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Capture;
using SharpMarker.Rendering;

namespace SharpMarker.Services.Capture;

internal sealed record CaptureBundleMark( int? Number, string Kind, BundleBounds Fractions, BundleBounds Pixels, string Color, string? Text,
        int? Callout, int? ArrowLabel, int? ArrowTarget, int? ArrowStartTarget, string? Note = null )
{
    [JsonIgnore]
    internal CaptureBadgeAnchor? Anchor { get; init; }
}

internal readonly record struct BundleBounds( float Left, float Top, float Right, float Bottom )
{
    internal BundleBounds Divide( float width, float height ) => new( Left / width, Top / height, Right / width, Bottom / height );
}

internal sealed record CaptureBundleManifest( CaptureBundleMark[] Marks, CaptureBundleMark[]? Unnumbered )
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
        var visible = CaptureMarkGeometry.Read( scene, drawingOrder, kinds, context, view, toPixels, crop.Bounds, stop );
        var redactions = new List<Rect2>( );
        var numbers = new Dictionary<ShapeId, int>( visible.Count );

        foreach ( var mark in visible )
        {
            if ( mark.Number is { } number )
            {
                numbers.Add( mark.Shape.Id, number );
            }

            if ( hideObscuredDetails && RedactionKind.Hides( mark.Shape ) )
            {
                redactions.Add( mark.Pixels );
            }
        }

        var marks = new CaptureBundleMark[visible.Count];
        for ( var index = 0; index < visible.Count; index++ )
        {
            var mark = visible[index];
            var note = scene.QuestionNotes.GetValueOrDefault( mark.Shape.Id );
            var hide = hideObscuredDetails && mark.Clipped || OverlapsAny( mark.Pixels, redactions );
            var details = Describe( mark.Shape, mark.Pixels, crop, kinds, numbers, hide );
            marks[index] = details with { Anchor = mark.Anchor, Note = string.IsNullOrEmpty( note ) ? null : note };
        }

        return marks;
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

        return new( NumberOf( numbers, shape.Id ), kinds.For( shape ).TypeName, bounds.Divide( crop.Width, crop.Height ), bounds, shape.Style.Stroke.ToHex( ),
            details.Text, details.Callout, details.ArrowLabel, target, otherTarget );
    }

    private static int? NumberOf( Dictionary<ShapeId, int> numbers, ShapeId? shape ) =>
        shape is { } id && numbers.TryGetValue( id, out var number ) ? number : null;

    internal static string Summary( string question, CaptureBundleMark[] marks, string guide, string unnumberedHeading )
    {
        var summary = new StringBuilder( Inline( question ) );
        summary.Append( '\n' ).Append( '\n' ).Append( guide ).Append( '\n' ).Append( '\n' );

        var underHeading = false;
        foreach ( var mark in marks )
        {
            if ( mark.Number is null && !underHeading )
            {
                summary.Append( "\n## " ).Append( unnumberedHeading ).Append( "\n\n" );
                underHeading = true;
            }

            AppendMark( summary, mark );
        }

        return summary.ToString( );
    }

    private static void AppendMark( StringBuilder summary, CaptureBundleMark mark )
    {
        summary.Append( "- " );
        if ( mark.Number is { } number )
        {
            summary.Append( CultureInfo.InvariantCulture, $"#{number} " );
        }

        summary.Append( CultureInfo.InvariantCulture, $"{mark.Kind} ({mark.Fractions.Left:0.00}, {mark.Fractions.Top:0.00})" );
        AppendDetails( summary, mark );
        if ( mark.Note is { Length: > 0 } note )
        {
            summary.Append( CultureInfo.InvariantCulture, $": {Inline( note )}" );
        }

        summary.Append( '\n' );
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
            if ( candidate.Intersect( rectangle ) is { IsEmpty: false } )
            {
                return true;
            }
        }

        return false;
    }
}
