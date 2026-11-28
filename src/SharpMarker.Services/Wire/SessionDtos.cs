using System.Collections.Immutable;
using System.Text.Json.Serialization;
using SharpMarker.Domain;
using DomainTokens = global::SharpMarker.Domain;

namespace SharpMarker.Services.Wire;

public sealed record InfoDto( Guid Id, string Name, DateTimeOffset CreatedUtc );

public sealed record AssetDto( string Id, string MediaType, int Width, int Height, long Bytes );

/// <summary>The tool settings. <c>ShapePen</c> is only read, to open sessions saved while Shape Pen was a switch on the Pen.</summary>
public sealed record ToolsDto(
    Tool CurrentTool,
    float MinThickness,
    float MaxThickness,
    int SmoothingPasses,
    Dictionary<Tool, StyleDto> Styles,
    TextStyleDto Text,
    PolygonGenerator? Polygon = null,
    string? LastFill = null,
    ArrowDefaults? Arrow = null,
    bool ShapePen = false,
    RedactionDefaults? Redaction = null,
    [property: JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingNull )]
    string? StampGlyph = null,
    [property: JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingNull )]
    float? StampSize = null );

public sealed record StyleDto( string Stroke, float Width, string? Fill, float Opacity, LineCap Cap, LineJoin Join );

public sealed record TextStyleDto( string Family, float Size, int Weight, bool Italic, TextAlign Align, bool Halo, string? Background );

public sealed record PlacementDto( float X, float Y, float Rotation );

public sealed record PointDto( float X, float Y );

public sealed record SizeDto( float Width, float Height );

public sealed record RectDto( float Left, float Top, float Right, float Bottom );

[JsonPolymorphic( TypeDiscriminatorPropertyName = "type" )]
[JsonDerivedType( typeof( StrokeDto ), DomainTokens.DrawingKindNames.Stroke )]
[JsonDerivedType( typeof( LineDto ), DomainTokens.DrawingKindNames.Line )]
[JsonDerivedType( typeof( ArrowDto ), DomainTokens.DrawingKindNames.Arrow )]
[JsonDerivedType( typeof( RectangleDto ), DomainTokens.DrawingKindNames.Rectangle )]
[JsonDerivedType( typeof( EllipseDto ), DomainTokens.DrawingKindNames.Ellipse )]
[JsonDerivedType( typeof( PolygonDto ), DomainTokens.DrawingKindNames.Polygon )]
[JsonDerivedType( typeof( StampDto ), DomainTokens.DrawingKindNames.Stamp )]
[JsonDerivedType( typeof( CalloutDto ), DomainTokens.DrawingKindNames.Callout )]
[JsonDerivedType( typeof( TextDto ), DomainTokens.DrawingKindNames.Text )]
[JsonDerivedType( typeof( ImageDto ), DomainTokens.DrawingKindNames.Image )]
[JsonDerivedType( typeof( RedactionDto ), DomainTokens.DrawingKindNames.Redaction )]
public abstract record ShapeDto( Guid Id, PlacementDto Placement, StyleDto Style, Guid? Group, bool Locked, string Geometry );

public sealed record StrokeDto( Guid Id, PlacementDto Placement, StyleDto Style, Guid? Group, bool Locked, string Geometry )
    : ShapeDto( Id, Placement, Style, Group, Locked, Geometry );

public sealed record LineDto( Guid Id, PlacementDto Placement, StyleDto Style, Guid? Group, bool Locked, string Geometry )
    : ShapeDto( Id, Placement, Style, Group, Locked, Geometry );

public sealed record ArrowDto( Guid Id, PlacementDto Placement, StyleDto Style, Guid? Group, bool Locked, string Geometry )
    : ShapeDto( Id, Placement, Style, Group, Locked, Geometry );

public sealed record RectangleDto( Guid Id, PlacementDto Placement, StyleDto Style, Guid? Group, bool Locked, string Geometry )
    : ShapeDto( Id, Placement, Style, Group, Locked, Geometry );

public sealed record EllipseDto( Guid Id, PlacementDto Placement, StyleDto Style, Guid? Group, bool Locked, string Geometry )
    : ShapeDto( Id, Placement, Style, Group, Locked, Geometry );

public sealed record PolygonDto( Guid Id, PlacementDto Placement, StyleDto Style, Guid? Group, bool Locked, string Geometry )
    : ShapeDto( Id, Placement, Style, Group, Locked, Geometry );

public sealed record StampDto( Guid Id, PlacementDto Placement, StyleDto Style, Guid? Group, bool Locked, string Geometry )
    : ShapeDto( Id, Placement, Style, Group, Locked, Geometry );

public sealed record CalloutDto( Guid Id, PlacementDto Placement, StyleDto Style, Guid? Group, bool Locked, string Geometry )
    : ShapeDto( Id, Placement, Style, Group, Locked, Geometry );

public sealed record TextDto( Guid Id, PlacementDto Placement, StyleDto Style, Guid? Group, bool Locked, string Geometry )
    : ShapeDto( Id, Placement, Style, Group, Locked, Geometry );

public sealed record ImageDto( Guid Id, PlacementDto Placement, StyleDto Style, Guid? Group, bool Locked, string Geometry )
    : ShapeDto( Id, Placement, Style, Group, Locked, Geometry );

public sealed record RedactionDto( Guid Id, PlacementDto Placement, StyleDto Style, Guid? Group, bool Locked, string Geometry )
    : ShapeDto( Id, Placement, Style, Group, Locked, Geometry );

[JsonPolymorphic( TypeDiscriminatorPropertyName = "type" )]
[JsonDerivedType( typeof( StrokeGeometry ), DomainTokens.DrawingKindNames.Stroke )]
[JsonDerivedType( typeof( LineGeometry ), DomainTokens.DrawingKindNames.Line )]
[JsonDerivedType( typeof( ArrowGeometry ), DomainTokens.DrawingKindNames.Arrow )]
[JsonDerivedType( typeof( RectangleGeometry ), DomainTokens.DrawingKindNames.Rectangle )]
[JsonDerivedType( typeof( EllipseGeometry ), DomainTokens.DrawingKindNames.Ellipse )]
[JsonDerivedType( typeof( PolygonGeometry ), DomainTokens.DrawingKindNames.Polygon )]
[JsonDerivedType( typeof( StampGeometry ), DomainTokens.DrawingKindNames.Stamp )]
[JsonDerivedType( typeof( CalloutGeometry ), DomainTokens.DrawingKindNames.Callout )]
[JsonDerivedType( typeof( TextGeometry ), DomainTokens.DrawingKindNames.Text )]
[JsonDerivedType( typeof( ImageGeometry ), DomainTokens.DrawingKindNames.Image )]
[JsonDerivedType( typeof( RedactionGeometry ), DomainTokens.DrawingKindNames.Redaction )]
public abstract record GeometryDto;

public sealed record StrokeGeometry(
    [property: JsonConverter( typeof( PointsConverter ) )]
    ImmutableArray<Point2> Points,
    ImmutableArray<float>? Pressure,
    StrokeKind Kind ) : GeometryDto;

public sealed record LineGeometry( PointDto Start, PointDto End ) : GeometryDto;

public sealed record ArrowGeometry(
    PointDto Start,
    PointDto End,
    ArrowStyle ArrowStyle,
    ArrowHeads Heads,
    float Bend,
    float HeadLength,
    float HeadAngle,
    int? Label,
    float LabelSize = 16,
    [property: JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingNull )]
    Guid? StartAttachment = null,
    [property: JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingNull )]
    Guid? EndAttachment = null ) : GeometryDto;

public sealed record RectangleGeometry( SizeDto Size, float CornerRadius ) : GeometryDto;

public sealed record EllipseGeometry( SizeDto Size ) : GeometryDto;

public sealed record PolygonGeometry(
    [property: JsonConverter( typeof( PointsConverter ) )]
    ImmutableArray<Point2> Vertices,
    PolygonGeneratorKind Generator,
    int Sides,
    float Skew ) : GeometryDto;

public sealed record StampGeometry( StampGlyph Glyph, float Size ) : GeometryDto;

public sealed record CalloutGeometry( int Number, float Radius ) : GeometryDto;

public sealed record TextGeometry( string Text, TextStyleDto TextStyle, float? WrapWidth ) : GeometryDto;

public sealed record ImageGeometry( string Asset, SizeDto Size, RectDto? Crop ) : GeometryDto;

public sealed record RedactionGeometry( RedactionAreaKind Area, SizeDto Size, RedactionMode Mode, float Strength ) : GeometryDto;
