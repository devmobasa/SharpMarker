using System.Collections.Immutable;
using System.Text.Json;
using Wayscriber.Config;
using Wayscriber.Domain;

namespace Wayscriber.Services.Import;

internal sealed partial class WayscriberSession
{
    private const float DefaultStrokeWidthPixels = 2;

    private const float DefaultArrowHeadLengthPixels = 20;

    private const float DefaultArrowHeadAngleDegrees = 26;

    private const float DefaultRedactionStrength = 12;

    private const float MaximumBadgeSizePoints = 10_000;

    private static readonly Style BaseCalloutStyle = new(
        new Rgba( 0, 0, 0 ), CalloutLimits.DefaultWidth, new Rgba( 0, 0, 0 ), 1, LineCap.Round, LineJoin.Round );

    private Shape? ConvertShape( string kind, JsonElement value, BoardLook look )
    {
        var id = ShapeId.New( );
        var placement = new Placement( Point( value, "x", "y" ), 0 );
        var style = ReadStyle( value );

        return kind switch
        {
            "Freehand" or "MarkerStroke" or "FreehandPressure" => Stroke( kind, value ),
            "Line" => new LineShape
            {
                Id = id,
                Placement = default,
                Style = style,
                Start = Point( value, "x1", "y1" ),
                End = Point( value, "x2", "y2" )
            },
            "Arrow" => Arrow( value, style ),
            "Rect" => new RectangleShape
            {
                Id = id,
                Placement = placement,
                Style = style,
                Size = Size( value )
            },
            "Ellipse" => Ellipse( value, style ),
            "Polygon" => new PolygonShape
            {
                Id = id,
                Placement = default,
                Style = style,
                Vertices = Points( value )
            },
            "Text" => Text( value, style, look ),
            "StickyNote" => StickyNote( value ),
            "StepMarker" => StepMarker( value, placement, style ),
            "Image" => Image( value ),
            "BlurRect" => new RedactionShape
            {
                Id = id,
                Placement = placement,
                Style = style,
                Area = new( RedactionAreaKind.Rectangle, Size( value ) ),
                Mode = Redaction( Word( value, "style", "gaussian" ) ),
                Strength = Number( value, "strength", DefaultRedactionStrength )
            },
            _ => null
        };
    }

    private static Style ReadStyle( JsonElement value )
    {
        var color = value.TryGetProperty( "color", out var field ) ? Color( field ) : new Rgba( 0, 0, 0 );
        Rgba? fill = null;
        if ( Flag( value, "fill" ) )
        {
            fill = value.TryGetProperty( "fill_color", out var filled ) && filled.ValueKind == JsonValueKind.Object ? Color( filled ) : color;
        }

        return new( color, Number( value, "thick", DefaultStrokeWidthPixels ), fill, 1, LineCap.Round, LineJoin.Round );
    }

    private static ImmutableArray<Point2> Points( JsonElement value, int dimensions = 2 ) => value
        .GetProperty( "points" )
        .EnumerateArray( )
        .Select( point => TuplePoint( point, dimensions ) )
        .ToImmutableArray( );

    private static Point2 TuplePoint( JsonElement tuple, int dimensions )
    {
        if ( tuple.ValueKind != JsonValueKind.Array || tuple.GetArrayLength( ) != dimensions )
        {
            throw new FormatException( );
        }

        return new( tuple[0].GetSingle( ), tuple[1].GetSingle( ) );
    }

    private static StrokeShape Stroke( string kind, JsonElement value )
    {
        var points = Points( value, kind == "FreehandPressure" ? 3 : 2 );
        var style = ReadStyle( value );
        ImmutableArray<float>? pressure = null;
        if ( kind == "FreehandPressure" )
        {
            var widths = PressureWidths( value );
            var width = widths.Max( );
            style = style with { Width = width };
            pressure = widths
                .Select( sample => sample / width )
                .ToImmutableArray( );
        }

        return new StrokeShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = style,
            Points = points,
            Pressure = pressure,
            Kind = kind == "MarkerStroke" ? StrokeKind.Highlighter : StrokeKind.Pen
        };
    }

    private static float[] PressureWidths( JsonElement value ) => value
        .GetProperty( "points" )
        .EnumerateArray( )
        .Select( point => point[2].GetSingle( ) )
        .ToArray( );

    private static EllipseShape Ellipse( JsonElement value, Style style )
    {
        var rx = Number( value, "rx" );
        var ry = Number( value, "ry" );
        var origin = new Point2( Number( value, "cx" ) - rx, Number( value, "cy" ) - ry );

        return new EllipseShape
        {
            Id = ShapeId.New( ),
            Placement = new( origin, 0 ),
            Style = style,
            Size = new( rx * 2, ry * 2 )
        };
    }

    private static ArrowShape Arrow( JsonElement value, Style style )
    {
        var kind = Word( value, "style", "standard" );
        var headAtEnd = Flag( value, "head_at_end", true );
        var heads = headAtEnd ? ArrowHeads.End : ArrowHeads.Start;
        var bend = Number( value, "bend" );
        if ( kind == "double" )
        {
            heads = ArrowHeads.Both;
        }

        var (label, labelSize) = ReadArrowLabel( value );

        return new ArrowShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = style,
            Start = Point( value, "x1", "y1" ),
            End = Point( value, "x2", "y2" ),
            Heads = heads,
            ArrowStyle = ArrowKind( kind ),
            // Rust bends left of tail-to-selected-head; native curves use the fixed Start-to-End normal.
            Bend = headAtEnd ? -bend : bend,
            HeadLength = Number( value, "arrow_length", DefaultArrowHeadLengthPixels ),
            HeadAngle = Number( value, "arrow_angle", DefaultArrowHeadAngleDegrees ),
            Label = label,
            LabelSize = labelSize
        };
    }

    private static CalloutShape StepMarker( JsonElement value, Placement placement, Style style )
    {
        var label = value.GetProperty( "label" );
        var (number, sizePixels) = ReadBadgeLabel( label );
        var radius = CalloutLimits.DefaultRadius;
        if ( sizePixels is { } pixels )
        {
            radius = Math.Clamp( pixels / CalloutLimits.LabelSizePerRadius, CalloutLimits.MinimumRadius, CalloutLimits.MaximumRadius );
        }

        return new CalloutShape
        {
            Id = ShapeId.New( ),
            Placement = placement,
            Style = CalloutColor.Recolored( BaseCalloutStyle, style.Stroke ),
            Number = number,
            Radius = radius
        };
    }

    private static (int? Number, float Size) ReadArrowLabel( JsonElement value )
    {
        if ( !value.TryGetProperty( "label", out var field ) || field.ValueKind == JsonValueKind.Null )
        {
            return (null, ArrowDefaults.DefaultLabelSize);
        }

        var (number, sizePixels) = ReadBadgeLabel( field );
        var labelSize = ArrowDefaults.DefaultLabelSize;
        if ( sizePixels is { } pixels )
        {
            labelSize = Math.Clamp( pixels, ArrowDefaults.MinimumLabelSize, ArrowDefaults.MaximumLabelSize );
        }

        return (number, labelSize);
    }

    private static (int Number, float? SizePixels) ReadBadgeLabel( JsonElement label )
    {
        if ( label.ValueKind != JsonValueKind.Object )
        {
            throw new FormatException( );
        }

        var number = label
            .GetProperty( "value" )
            .GetInt32( );
        if ( number < 1 )
        {
            throw new FormatException( );
        }

        float? sizePixels = null;
        if ( label.TryGetProperty( "size", out var field ) )
        {
            var points = field.GetSingle( );
            if ( !float.IsFinite( points ) || points is <= 0 or > MaximumBadgeSizePoints )
            {
                throw new FormatException( );
            }

            sizePixels = points * WayscriberTypography.PixelsPerPoint;
        }

        return (number, sizePixels);
    }

    private static ArrowStyle ArrowKind( string kind ) => kind switch
    {
        "standard" or "double" => ArrowStyle.Standard,
        "pointy" => ArrowStyle.Pointy,
        "curved" => ArrowStyle.Curved,
        _ => throw new FormatException( )
    };

    private static RedactionMode Redaction( string kind ) => kind switch
    {
        "gaussian" => RedactionMode.Blur,
        "pixelate" => RedactionMode.Pixelate,
        "secure" => RedactionMode.Secure,
        "black-out" => RedactionMode.BlackOut,
        _ => throw new FormatException( )
    };
}
