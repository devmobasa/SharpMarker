using System.Collections.Immutable;
using SharpMarker.Domain;

namespace SharpMarker.Services.Wire;

internal static class ShapeWire
{
    internal static PointDto Point( Point2 point ) => new( point.X, point.Y );

    internal static Point2 Point( PointDto point ) => new( point.X, point.Y );

    internal static SizeDto Size( Size2 size ) => new( size.Width, size.Height );

    internal static Size2 Size( SizeDto size ) => new( size.Width, size.Height );

    internal static StyleDto Style( Style style ) => new( style.Stroke.ToHex( ), style.Width, style.Fill?.ToHex( ), style.Opacity, style.Cap, style.Join );

    internal static Style Style( StyleDto style ) => new( Color( style.Stroke ), style.Width, style.Fill is null ? null : Color( style.Fill ), style.Opacity,
        style.Cap, style.Join );

    internal static TextStyleDto TextStyle( TextStyle text ) => new( text.Family, text.Size, text.Weight, text.Italic, text.Align, text.Halo,
        text.Background?.ToHex( ) );

    internal static TextStyle TextStyle( TextStyleDto text ) => new( text.Family, text.Size, text.Weight, text.Italic, text.Align, text.Halo,
        text.Background is null ? null : Color( text.Background ) );

    internal static Rgba Color( string text ) => Rgba.TryParseHex( text, out var color ) ? color : throw new ArgumentException( "Invalid color." );

    internal static GeometryDto Geometry( Shape shape ) => shape switch
    {
        StrokeShape value => new StrokeGeometry( value.Points, value.Pressure, value.Kind ),
        LineShape value => new LineGeometry( Point( value.Start ), Point( value.End ) ),
        ArrowShape value => new ArrowGeometry( Point( value.Start ), Point( value.End ), value.ArrowStyle, value.Heads, value.Bend, value.HeadLength,
            value.HeadAngle, value.Label, value.LabelSize, value.StartAttachment?.Value, value.EndAttachment?.Value ),
        RectangleShape value => new RectangleGeometry( Size( value.Size ), value.CornerRadius ),
        EllipseShape value => new EllipseGeometry( Size( value.Size ) ),
        PolygonShape value => new PolygonGeometry( value.Vertices, value.Generator.Kind, value.Generator.Sides, value.Generator.Skew ),
        StampShape value => new StampGeometry( value.Glyph, value.Size ),
        CalloutShape value => new CalloutGeometry( value.Number, value.Radius ),
        TextShape value => new TextGeometry( value.Text, TextStyle( value.TextStyle ), value.WrapWidth ),
        ImageShape value => new ImageGeometry( value.Asset.Sha256Hex, Size( value.Size ),
            value.Crop is { } crop ? new RectDto( crop.Left, crop.Top, crop.Right, crop.Bottom ) : null ),
        RedactionShape value => new RedactionGeometry( value.Area.Kind, Size( value.Area.Size ), value.Mode, value.Strength ),
        _ => throw new ArgumentException( "Unknown shape." )
    };

    internal static ShapeDto Pack( Shape shape, string geometry )
    {
        var id = shape.Id.Value;
        var placement = new PlacementDto( shape.Placement.Origin.X, shape.Placement.Origin.Y, shape.Placement.Rotation );
        var style = Style( shape.Style );
        var group = shape.Group?.Value;
        var locked = shape.Locked;

        return shape switch
        {
            StrokeShape => new StrokeDto( id, placement, style, group, locked, geometry ),
            LineShape => new LineDto( id, placement, style, group, locked, geometry ),
            ArrowShape => new ArrowDto( id, placement, style, group, locked, geometry ),
            RectangleShape => new RectangleDto( id, placement, style, group, locked, geometry ),
            EllipseShape => new EllipseDto( id, placement, style, group, locked, geometry ),
            PolygonShape => new PolygonDto( id, placement, style, group, locked, geometry ),
            StampShape => new StampDto( id, placement, style, group, locked, geometry ),
            CalloutShape => new CalloutDto( id, placement, style, group, locked, geometry ),
            TextShape => new TextDto( id, placement, style, group, locked, geometry ),
            ImageShape => new ImageDto( id, placement, style, group, locked, geometry ),
            RedactionShape => new RedactionDto( id, placement, style, group, locked, geometry ),
            _ => throw new ArgumentException( "Unknown shape." )
        };
    }

    internal static Shape Unpack( ShapeDto dto, GeometryDto geometry )
    {
        var id = new ShapeId( dto.Id );
        var style = Style( dto.Style );
        var placement = new Placement( new Point2( dto.Placement.X, dto.Placement.Y ), dto.Placement.Rotation );
        Shape shape = (dto, geometry) switch
        {
            (StrokeDto, StrokeGeometry g ) => new StrokeShape
            {
                Id = id,
                Style = style,
                Placement = placement,
                Points = g.Points,
                Pressure = g.Pressure,
                Kind = g.Kind
            },
            (LineDto, LineGeometry g ) => new LineShape
            {
                Id = id,
                Style = style,
                Placement = placement,
                Start = Point( g.Start ),
                End = Point( g.End )
            },
            (ArrowDto, ArrowGeometry g ) => new ArrowShape
            {
                Id = id,
                Style = style,
                Placement = placement,
                Start = Point( g.Start ),
                End = Point( g.End ),
                ArrowStyle = g.ArrowStyle,
                Heads = g.Heads,
                Bend = g.Bend,
                HeadLength = g.HeadLength,
                HeadAngle = g.HeadAngle,
                Label = g.Label,
                LabelSize = g.LabelSize,
                StartAttachment = g.StartAttachment is { } start ? new( start ) : null,
                EndAttachment = g.EndAttachment is { } end ? new( end ) : null
            },
            (RectangleDto, RectangleGeometry g ) => new RectangleShape
            {
                Id = id,
                Style = style,
                Placement = placement,
                Size = Size( g.Size ),
                CornerRadius = g.CornerRadius
            },
            (EllipseDto, EllipseGeometry g ) => new EllipseShape
            {
                Id = id,
                Style = style,
                Placement = placement,
                Size = Size( g.Size )
            },
            (PolygonDto, PolygonGeometry g ) => new PolygonShape
            {
                Id = id,
                Style = style,
                Placement = placement,
                Vertices = g.Vertices,
                Generator = new( g.Generator, g.Sides, g.Skew )
            },
            (StampDto, StampGeometry g ) => new StampShape
            {
                Id = id,
                Style = style,
                Placement = placement,
                Glyph = g.Glyph,
                Size = g.Size
            },
            (CalloutDto, CalloutGeometry g ) => new CalloutShape
            {
                Id = id,
                Style = style,
                Placement = placement,
                Number = g.Number,
                Radius = g.Radius
            },
            (TextDto, TextGeometry g ) => new TextShape
            {
                Id = id,
                Style = style,
                Placement = placement,
                Text = g.Text,
                TextStyle = TextStyle( g.TextStyle ),
                WrapWidth = g.WrapWidth
            },
            (ImageDto, ImageGeometry g ) => new ImageShape
            {
                Id = id,
                Style = style,
                Placement = placement,
                Asset = new( g.Asset ),
                Size = Size( g.Size ),
                Crop = g.Crop is { } crop ? new Rect2( crop.Left, crop.Top, crop.Right, crop.Bottom ) : null
            },
            (RedactionDto, RedactionGeometry g ) => new RedactionShape
            {
                Id = id,
                Style = style,
                Placement = placement,
                Area = new( g.Area, Size( g.Size ) ),
                Mode = g.Mode,
                Strength = g.Strength
            },
            _ => throw new GeometryException( )
        };

        return shape with { Group = dto.Group is { } group ? new GroupId( group ) : null, Locked = dto.Locked };
    }
}
