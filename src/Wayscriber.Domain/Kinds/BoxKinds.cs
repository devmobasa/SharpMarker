using System.Collections.Immutable;

namespace Wayscriber.Domain.Kinds;

public sealed class RectangleKind( ) : ShapeKind<RectangleShape>( DrawingKindNames.Rectangle,
    ShapeCapabilities.Resize | ShapeCapabilities.Rotate | ShapeCapabilities.Recolor | ShapeCapabilities.Fill )
{
    protected override bool WithinEditingRange( RectangleShape shape ) => Coordinate.Editable( shape.Size );

    protected override ShapeInspection Inspection( RectangleShape shape ) => new( float.IsFinite( shape.CornerRadius ) && shape.CornerRadius >= 0, [] );

    protected override Rect2 Bounds( RectangleShape shape, ShapeContext context ) => Box( shape.Size );

    protected override bool Hit( RectangleShape shape, Point2 point, float tolerance, ShapeContext context ) =>
        Box( shape.Size )
            .Inflate( tolerance + shape.Style.Width / 2 )
            .Contains( point );

    protected override RectangleShape ResizeGeometry( RectangleShape shape, Rect2 from, Rect2 to ) => shape with { Size = new( to.Width, to.Height ) };

    protected override RectangleShape Snapped( RectangleShape shape, PaperLattice lattice, (Point2 Start, Point2 End) drawn ) =>
        lattice.Box( shape.Placement.Origin, shape.Size ) is var (origin, size)
            ? shape with { Placement = shape.Placement with { Origin = origin }, Size = size }
            : shape;
}

public sealed class EllipseKind( ) : ShapeKind<EllipseShape>( DrawingKindNames.Ellipse,
    ShapeCapabilities.Resize | ShapeCapabilities.Rotate | ShapeCapabilities.Recolor | ShapeCapabilities.Fill )
{
    protected override bool WithinEditingRange( EllipseShape shape ) => Coordinate.Editable( shape.Size );

    protected override Rect2 Bounds( EllipseShape shape, ShapeContext context ) => Box( shape.Size );

    protected override bool Hit( EllipseShape shape, Point2 point, float tolerance, ShapeContext context ) =>
        Geometry.EllipseHit( Box( shape.Size ), point, tolerance + shape.Style.Width / 2 );

    public override bool Intersects( Shape shape, Rect2 worldBox, ShapeContext context ) =>
        RotatedIntersections.Ellipse( Bounds( ( EllipseShape ) shape, context ), shape.Placement, worldBox );

    protected override EllipseShape ResizeGeometry( EllipseShape shape, Rect2 from, Rect2 to ) => shape with { Size = new( to.Width, to.Height ) };

    /// <summary>An oval's box onto the paper, as a rectangle's.</summary>
    protected override EllipseShape Snapped( EllipseShape shape, PaperLattice lattice, (Point2 Start, Point2 End) drawn ) =>
        lattice.Box( shape.Placement.Origin, shape.Size ) is var (origin, size)
            ? shape with { Placement = shape.Placement with { Origin = origin }, Size = size }
            : shape;
}

public sealed class CalloutKind( )
    : ShapeKind<CalloutShape>( DrawingKindNames.Callout, ShapeCapabilities.Resize | ShapeCapabilities.Recolor | ShapeCapabilities.Fill )
{
    public override IReadOnlyList<HandleSpec> Handles( Shape shape, ShapeContext context ) =>
        [new( new( LocalNames.Radius ), new( (( CalloutShape ) shape).Radius, 0 ) )];

    public override Shape MoveHandle( Shape shape, HandleId handle, Point2 point, HandleOptions options, ShapeContext context ) =>
        !Coordinate.Editable( point )
            ? shape
            :
            handle.Value == LocalNames.Radius
                ?
                SetProperty( shape, new( DrawingPropertyNames.Radius ),
                    new PropertyValue.Number( Math.Clamp( (point - default( Point2 )).Length, CalloutLimits.MinimumRadius, CalloutLimits.MaximumRadius ) ),
                    context )
                : throw new ArgumentException( "Unknown radius handle", nameof( handle ) );

    protected override bool WithinEditingRange( CalloutShape shape ) => Coordinate.Editable( shape.Radius );

    protected override Style Recolored( Style style, Rgba color ) => CalloutColor.Recolored( style, color );

    protected override CalloutShape PasteCounters( CalloutShape shape, ref ShapeCounters counters )
    {
        var number = counters.NextCallout;
        counters = counters with { NextCallout = checked(number + 1) };

        return shape with { Number = number };
    }

    protected override ShapeInspection Inspection( CalloutShape shape ) => new( base.Inspection( shape )
                                                                                    .Valid &&
                                                                                shape.Number > 0, [], shape.Number );

    protected override Rect2 Bounds( CalloutShape shape, ShapeContext context ) => new( -shape.Radius, -shape.Radius, shape.Radius, shape.Radius );

    protected override bool Hit( CalloutShape shape, Point2 point, float tolerance, ShapeContext context ) =>
        Geometry.SegmentDistance( point, default, default ) <= shape.Radius + tolerance + shape.Style.Width / 2;

    protected override CalloutShape ResizeGeometry( CalloutShape shape, Rect2 from, Rect2 to ) => shape with
    {
        Radius = Math.Clamp( MathF.Max( to.Width, to.Height ) / 2, CalloutLimits.MinimumRadius, CalloutLimits.MaximumRadius )
    };

    protected override IEnumerable<PropertySpec> SpecificProperties( CalloutShape shape ) =>
        [Number( DrawingPropertyNames.Radius, DomainText.Captions.Radius, shape.Radius, CalloutLimits.MinimumRadius, CalloutLimits.MaximumRadius )];

    protected override CalloutShape SetSpecific( CalloutShape shape, string id, PropertyValue value ) => id == DrawingPropertyNames.Radius
        ? shape with { Radius = (( PropertyValue.Number ) value).Value }
        : base.SetSpecific( shape, id, value );
}

public sealed class ImageKind( ) : ShapeKind<ImageShape>( DrawingKindNames.Image,
    ShapeCapabilities.Resize | ShapeCapabilities.Rotate | ShapeCapabilities.KeepAspect | ShapeCapabilities.Image )
{
    /// <summary>The image behind a shape whose kind has the Image capability; image editors read it here instead of casting.</summary>
    public static ImageShape Content( Shape source ) => ( ImageShape ) source;

    protected override bool WithinEditingRange( ImageShape shape ) => Coordinate.Editable( shape.Size );

    protected override ShapeInspection Inspection( ImageShape shape, IReadOnlyDictionary<AssetId, AssetInfo> assets )
    {
        var valid = shape.Size is { Width: > 0, Height: > 0 };
        if ( shape.Crop is { } crop )
        {
            valid &= assets.TryGetValue( shape.Asset, out var info ) &&
                     crop is { Width: >= 1, Height: >= 1, Left: >= 0, Top: >= 0 } &&
                     crop.Right <= info.Width &&
                     crop.Bottom <= info.Height &&
                     crop.Left == MathF.Truncate( crop.Left ) &&
                     crop.Top == MathF.Truncate( crop.Top ) &&
                     crop.Right == MathF.Truncate( crop.Right ) &&
                     crop.Bottom == MathF.Truncate( crop.Bottom );
        }

        return new( valid, References( shape ) );
    }

    protected override ImmutableArray<AssetId> References( ImageShape shape ) => [shape.Asset];

    protected override Rect2 Bounds( ImageShape shape, ShapeContext context ) => Box( shape.Size );

    protected override bool Hit( ImageShape shape, Point2 point, float tolerance, ShapeContext context ) =>
        Box( shape.Size )
            .Inflate( tolerance )
            .Contains( point );

    protected override ImageShape ResizeGeometry( ImageShape shape, Rect2 from, Rect2 to ) => shape with
    {
        Size = new( MathF.Max( 1, to.Width ), MathF.Max( 1, to.Height ) )
    };
}

public sealed class TextKind( ) : ShapeKind<TextShape>( DrawingKindNames.Text,
    ShapeCapabilities.Resize | ShapeCapabilities.Rotate | ShapeCapabilities.Recolor | ShapeCapabilities.Text | ShapeCapabilities.KeepAspect )
{
    /// <summary>A note is wrapped text on a background card (F12); plain text keeps the Text name even with a background.</summary>
    protected override string Name( TextShape shape ) => StickyNotes.IsNote( shape ) ? DomainText.Captions.StickyNote : DomainText.Captions.Text;

    /// <summary>The text behind a shape whose kind has the Text capability; text editors read it here instead of casting.</summary>
    public static TextShape Content( Shape source ) => ( TextShape ) source;

    public static TextCaretGeometry CaretGeometry( Shape source, ShapeContext context )
    {
        var shape = ( TextShape ) source;
        var layout = context.TextLayout.Layout( shape.Text, shape.TextStyle, shape.WrapWidth );
        var bounds = TextBackdrop.Frame( layout, shape.TextStyle, shape.WrapWidth );
        var line = layout.Lines.LastOrDefault( );
        var height = line is { Height: > 0 } ? line.Height : layout.Size.Height / Math.Max( 1, layout.Lines.Length );
        var position = new Point2( line is null || line.Carets.IsEmpty ? 0 : line.Carets[^1].X, line?.Top ?? 0 );

        return new( shape.Placement.Transform( bounds ), position, height, shape.TextStyle );
    }

    public static Shape WithWrapWidth( Shape source, float? width, ShapeContext context )
    {
        if ( width is { } value && (!Coordinate.Editable( value ) || value <= 0) )
        {
            throw new ArgumentOutOfRangeException( nameof( width ) );
        }

        var before = ( TextShape ) source;
        var after = before with { WrapWidth = width };
        var oldLayout = context.TextLayout.Layout( before.Text, before.TextStyle, before.WrapWidth );
        var newLayout = context.TextLayout.Layout( after.Text, after.TextStyle, after.WrapWidth );
        var oldAnchor = new Point2( oldLayout
            .Lines[0]
            .Carets[0].X, oldLayout.Lines[0].Baseline );

        var newAnchor = new Point2( newLayout
            .Lines[0]
            .Carets[0].X, newLayout.Lines[0].Baseline );

        var oldFrame = TextBackdrop.Frame( oldLayout, before.TextStyle, before.WrapWidth );
        var newFrame = TextBackdrop.Frame( newLayout, after.TextStyle, after.WrapWidth );

        return ShapeTransforms.ApplyLocalChange( before, after, oldFrame, newFrame, oldAnchor, newAnchor );
    }

    protected override bool WithinEditingRange( TextShape shape ) => shape.WrapWidth is null || Coordinate.Editable( shape.WrapWidth.Value );

    protected override ShapeInspection Inspection( TextShape shape ) => new(
        shape is { Text: { Length: <= TextLimits.MaximumCharacters }, TextStyle: not null } &&
        !string.IsNullOrWhiteSpace( shape.TextStyle.Family ) &&
        float.IsFinite( shape.TextStyle.Size ) &&
        shape.TextStyle.Size is >= 8 and <= 200 &&
        shape.TextStyle.Weight is >= 100 and <= 900 &&
        Enum.IsDefined( shape.TextStyle.Align ) &&
        (shape.WrapWidth is null || float.IsFinite( shape.WrapWidth.Value ) && shape.WrapWidth > 0), [] );

    protected override Rect2 Bounds( TextShape shape, ShapeContext context ) =>
        TextBackdrop.Frame( context.TextLayout.Layout( shape.Text, shape.TextStyle, shape.WrapWidth ), shape.TextStyle, shape.WrapWidth );

    protected override Point2 FixedPoint( TextShape shape, ShapeContext context )
    {
        var lines = context.TextLayout.Layout( shape.Text, shape.TextStyle, shape.WrapWidth ).Lines;

        return lines.IsEmpty
            ? default
            : new( lines[0].Carets.IsEmpty
                ? 0
                : lines[0]
                    .Carets[0].X, lines[0].Baseline );
    }

    protected override bool Hit( TextShape shape, Point2 point, float tolerance, ShapeContext context ) => Bounds( shape, context )
        .Inflate( tolerance )
        .Contains( point );

    protected override TextShape ResizeGeometry( TextShape shape, Rect2 from, Rect2 to )
    {
        var ratio = from.Height == 0 ? 1 : to.Height / from.Height;
        var style = shape.TextStyle with { Size = Math.Clamp( shape.TextStyle.Size * ratio, 8, 200 ) };

        return shape with { TextStyle = style, WrapWidth = shape.WrapWidth is null ? null : MathF.Max( 1, TextBackdrop.WrapForWidth( style, to.Width ) ) };
    }

    protected override IEnumerable<PropertySpec> SpecificProperties( TextShape shape ) =>
    [
        new( new( DrawingPropertyNames.Text ), DomainText.Captions.Text, new PropertyValue.Text( shape.Text ) ),
        Number( DrawingPropertyNames.FontSize, DomainText.Captions.FontSize, shape.TextStyle.Size, 8, 200 ),
        new( new( DrawingPropertyNames.FontFamily ), DomainText.Captions.FontFamily, new PropertyValue.Text( shape.TextStyle.Family ) ),
        Number( DrawingPropertyNames.FontWeight, DomainText.Captions.Weight, shape.TextStyle.Weight, TextFormatting.MinimumWeight, TextFormatting.Black ),
        new( new( DrawingPropertyNames.FontItalic ), DomainText.Captions.Italic, new PropertyValue.Toggle( shape.TextStyle.Italic ) ),
        new( new( DrawingPropertyNames.TextHalo ), DomainText.Captions.TextHalo, new PropertyValue.Toggle( shape.TextStyle.Halo ) ),
        new( new( DrawingPropertyNames.Background ), DomainText.Captions.Background, new PropertyValue.Color( shape.TextStyle.Background ) )
    ];

    protected override TextShape SetSpecific( TextShape shape, string id, PropertyValue value ) => id switch
    {
        DrawingPropertyNames.Text => shape with { Text = (( PropertyValue.Text ) value).Value },
        DrawingPropertyNames.FontSize => shape with { TextStyle = shape.TextStyle with { Size = (( PropertyValue.Number ) value).Value } },
        DrawingPropertyNames.FontFamily => shape.TextStyle.Family.Equals( (( PropertyValue.Text ) value).Value, StringComparison.OrdinalIgnoreCase )
            ? shape
            : shape with { TextStyle = shape.TextStyle with { Family = (( PropertyValue.Text ) value).Value } },
        DrawingPropertyNames.Background => shape with { TextStyle = shape.TextStyle with { Background = (( PropertyValue.Color ) value).Value } },
        _ => SetFormatting( shape, id, value )
    };

    private TextShape SetFormatting( TextShape shape, string id, PropertyValue value )
    {
        var text = TextFormatting.WithProperty( shape.TextStyle, id, value );
        if ( text is null )
        {
            return base.SetSpecific( shape, id, value );
        }

        return shape with { TextStyle = text };
    }
}

public sealed class RedactionKind( ) : ShapeKind<RedactionShape>( DrawingKindNames.Redaction, ShapeCapabilities.Resize | ShapeCapabilities.Rotate )
{
    /// <summary>The dark grey of Secure, also shown wherever a redaction's own pixels cannot be made.</summary>
    public static readonly Rgba SecureFill = new( 28, 31, 38 );

    private static readonly Rgba BlackOutFill = new( 0, 0, 0 );

    /// <summary>Whether a shape is a redaction, of any mode: an export that keeps what lies under shapes would keep what it hides.</summary>
    public static bool Hides( Shape shape ) => shape is RedactionShape;

    /// <summary>The mode of a blur or pixelate redaction, which hides content only visually; null for every other shape.</summary>
    public static RedactionMode? VisualOnlyMode( Shape shape ) =>
        shape is RedactionShape redaction && IsVisualOnly( redaction.Mode ) ? redaction.Mode : null;

    /// <summary>A visual-only redaction changed to Secure; every other shape is returned unchanged.</summary>
    public static Shape Secured( Shape shape ) => shape is RedactionShape redaction && IsVisualOnly( redaction.Mode )
        ? redaction with { Mode = RedactionMode.Secure }
        : shape;

    /// <summary>Whether a redaction hides what it covers for good, as Secure and Black out do.</summary>
    public static bool HidesContent( RedactionShape redaction ) => !IsVisualOnly( redaction.Mode );

    /// <summary>The colour a mode fills its area with; none for Blur and Pixelate, which show what they cover, filtered.</summary>
    public static Rgba? Fill( RedactionMode mode ) => mode switch
    {
        RedactionMode.Secure => SecureFill,
        RedactionMode.BlackOut => BlackOutFill,
        _ => null
    };

    /// <summary>A redaction's area in its own coordinates, which an ellipse fills to its edges.</summary>
    public static Rect2 LocalArea( RedactionShape redaction ) => Box( redaction.Area.Size );

    /// <summary>The box around a redaction's area where it stands on the page.</summary>
    public static Rect2 WorldArea( RedactionShape redaction )
    {
        var local = LocalArea( redaction );

        return redaction
            .Placement.Transform( local )
            .Transform( local );
    }

    /// <summary>Whether a point of the page lies in a redaction's area, its edge included.</summary>
    public static bool Contains( RedactionShape redaction, Point2 point )
    {
        var local = Box( redaction.Area.Size );
        if ( !redaction.Placement.Transform( local ).TryInverse( out var inverse ) )
        {
            return false;
        }

        return IsInArea( redaction, inverse.Transform( point ), 0 );
    }

    private static bool IsVisualOnly( RedactionMode mode ) => mode is RedactionMode.Blur or RedactionMode.Pixelate;

    private static bool IsInArea( RedactionShape shape, Point2 point, float tolerance ) => shape.Area.Kind == RedactionAreaKind.Ellipse
        ? Geometry.EllipseHit( Box( shape.Area.Size ), point, tolerance )
        : Box( shape.Area.Size )
            .Inflate( tolerance )
            .Contains( point );

    protected override bool OpacityEditable( RedactionShape shape ) => false;

    protected override bool WithinEditingRange( RedactionShape shape ) => Coordinate.Editable( shape.Area.Size );

    protected override ShapeInspection Inspection( RedactionShape shape ) => new( base.Inspection( shape )
                                                                                      .Valid &&
                                                                                  Enum.IsDefined( shape.Mode ) &&
                                                                                  Enum.IsDefined( shape.Area.Kind ), [] );

    protected override Rect2 Bounds( RedactionShape shape, ShapeContext context ) => Box( shape.Area.Size );

    protected override bool Hit( RedactionShape shape, Point2 point, float tolerance, ShapeContext context ) => IsInArea( shape, point, tolerance );

    protected override RedactionShape ResizeGeometry( RedactionShape shape, Rect2 from, Rect2 to ) => shape with
    {
        Area = shape.Area with { Size = new( to.Width, to.Height ) }
    };

    protected override IEnumerable<PropertySpec> SpecificProperties( RedactionShape shape ) =>
    [
        Number( DrawingPropertyNames.Strength, DomainText.Captions.Strength, shape.Strength, 1, 50 ),
        new( new( DrawingPropertyNames.RedactionMode ), DomainText.Captions.Mode, new PropertyValue.Choice( DrawingChoices.RedactionModeValue( shape.Mode ) ),
            Choices: DrawingChoices.RedactionModes ),
        new( new( DrawingPropertyNames.RedactionArea ), DomainText.Captions.Area,
             new PropertyValue.Choice( DrawingChoices.RedactionAreaValue( shape.Area.Kind ) ),
            Choices: DrawingChoices.RedactionAreas )
    ];

    protected override RedactionShape SetSpecific( RedactionShape shape, string id, PropertyValue value ) =>
        new RedactionDefaults( shape.Mode, shape.Area.Kind, shape.Strength ).WithProperty( id, value ) is { } changed
            ? shape with { Mode = changed.Mode, Area = shape.Area with { Kind = changed.Area }, Strength = changed.Strength }
            : base.SetSpecific( shape, id, value );
}

public static class KindCatalog
{
    public static ShapeKindRegistry Create( ) => new( [
        new StrokeKindModule( ), new LineKind( ), new ArrowKind( ), new RectangleKind( ),
        new EllipseKind( ), new StampKind( ), new CalloutKind( ), new TextKind( ), new ImageKind( ), new PolygonKind( ), new RedactionKind( )
    ] );
}

file static class LocalNames
{
    internal const string Radius = "radius";
}
