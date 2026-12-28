using System.Collections.Immutable;

namespace Wayscriber.Domain;

public enum LineCap
{
    Butt, Round, Square
}

public enum LineJoin
{
    Miter, Round, Bevel
}

public enum TextAlign
{
    Left, Center, Right
}

public enum Tool
{
    Select, Pen, Highlighter, Line, Arrow, Rectangle, Ellipse, Callout, Text, Eraser, Laser, Spotlight, ClickHighlights, Image, Polygon,

    ShapePen, Redaction, Stamp
}

public sealed record Style
{
    public Rgba Stroke { get; init; }

    public float Width
    {
        get;
        init => field = Coordinate.Extent( value, nameof( Width ) );
    }

    public Rgba? Fill { get; init; }

    public float Opacity
    {
        get;
        init => field = Coordinate.Finite( value, nameof( Opacity ) ) is >= 0 and <= 1 ? value : throw new ArgumentOutOfRangeException( nameof( Opacity ) );
    }

    public LineCap Cap { get; init; }

    public LineJoin Join { get; init; }

    public Style( Rgba stroke, float width, Rgba? fill, float opacity, LineCap cap, LineJoin join )
    {
        Stroke = stroke;
        Width = width;
        Fill = fill;
        Opacity = opacity;
        Cap = cap;
        Join = join;
    }
}

public sealed record TextStyle(
    string Family,
    float Size,
    int Weight = 400,
    bool Italic = false,
    TextAlign Align = TextAlign.Left,
    bool Halo = false,
    Rgba? Background = null );

public sealed record ToolSettings
{
    public Tool CurrentTool { get; init; } = Tool.Pen;

    public ImmutableDictionary<Tool, Style> Styles { get; private init; } = ImmutableDictionary<Tool, Style>.Empty;

    public TextStyle Text { get; init; } = new( FontNames.Sans, 20, Halo: true );

    public float MinThickness { get; private init; }

    public float MaxThickness { get; private init; }

    public int SmoothingPasses { get; init; }

    public PolygonGenerator Polygon
    {
        get;
        init => field = Enum.IsDefined( value.Kind ) && Coordinate.Editable( value.Skew ) && value.Sides is >= 3 and <= 12
            ? value
            : throw new ArgumentException( "Invalid polygon defaults.", nameof( Polygon ) );
    } = new( PolygonGeneratorKind.Regular, 5 );

    public ArrowDefaults Arrow
    {
        get;
        init => field = value.IsValid( ) ? value : throw new ArgumentException( "Invalid arrow defaults.", nameof( Arrow ) );
    } = new( );

    public RedactionDefaults Redaction
    {
        get;
        init => field = value.IsValid( ) ? value : throw new ArgumentException( "Invalid redaction defaults.", nameof( Redaction ) );
    } = new( );

    public StampGlyph StampGlyph { get; init; } = StampGlyph.Check;

    public float StampSize { get; init; } = StampLimits.DefaultSize;

    public Rgba? LastFill { get; init; }

    /// <summary>The highlighter's opacity before <c>drawing.highlighterOpacity</c> chose another.</summary>
    public const float DefaultHighlighterOpacity = 0.35f;

    private ToolSettings( )
    {
    }

    /// <summary>
    /// Settings for a new session; new text has a contrasting halo unless <paramref name="text"/> says otherwise. The highlighter takes
    /// <paramref name="highlighterOpacity"/> with the width it derives from the pen, which may exceed the thickness range.
    /// </summary>
    public static ToolSettings Create( float thickness = 6, float minThickness = 1, float maxThickness = 50, TextStyle? text = null,
        float highlighterOpacity = DefaultHighlighterOpacity )
    {
        Coordinate.Extent( minThickness, nameof( minThickness ) );
        Coordinate.Extent( maxThickness, nameof( maxThickness ) );
        Coordinate.Finite( thickness, nameof( thickness ) );
        if ( maxThickness < minThickness )
        {
            throw new ArgumentOutOfRangeException( nameof( maxThickness ) );
        }

        if ( !float.IsFinite( highlighterOpacity ) || highlighterOpacity is < 0 or > 1 )
        {
            throw new ArgumentOutOfRangeException( nameof( highlighterOpacity ) );
        }

        var width = Math.Clamp( thickness, minThickness, maxThickness );

        return new ToolSettings
        {
            MinThickness = minThickness,
            MaxThickness = maxThickness,
            Text = text ?? new TextStyle( FontNames.Sans, 20, Halo: true ),
            Styles = Enum
                .GetValues<Tool>( )
                .ToImmutableDictionary( tool => tool,
                    tool => tool == Tool.Highlighter
                        ? new Style( new Rgba( 255, 230, 70 ), ToolDefaults.HighlighterWidth( width ), null, highlighterOpacity, LineCap.Round, LineJoin.Round )
                        : new Style( DrawingColors.Named( "red" ), DefaultWidth( tool, width, minThickness, maxThickness ),
                            tool == Tool.Callout ? DrawingColors.Named( "red" ) : null, 1, LineCap.Round, LineJoin.Round ) )
        };
    }

    /// <summary>The eraser keeps its own width (the pixel brush diameter); new sessions start it wider than the pen.</summary>
    private static float DefaultWidth( Tool tool, float width, float minimum, float maximum ) => tool switch
    {
        Tool.Callout => CalloutLimits.DefaultWidth,
        Tool.Stamp => StampLimits.DefaultWidth,
        Tool.Eraser => Math.Clamp( 4 * width, minimum, maximum ),
        _ => width
    };

    public ToolSettings WithDrawingSettings( ImmutableDictionary<Tool, Style> styles, TextStyle text, float minimum, float maximum, int smoothing )
    {
        var valid = FromSnapshot( CurrentTool, styles, text, minimum, maximum, smoothing );

        return this with
        {
            Styles = valid.Styles,
            Text = valid.Text,
            MinThickness = valid.MinThickness,
            MaxThickness = valid.MaxThickness,
            SmoothingPasses = valid.SmoothingPasses
        };
    }

    /// <summary>The style a tool draws with. The Shape Pen draws with the Pen's, as in Wayscriber.</summary>
    public Style StyleFor( Tool tool ) => Styles[tool == Tool.ShapePen ? Tool.Pen : tool];

    public static ToolSettings FromSnapshot( Tool current, ImmutableDictionary<Tool, Style> styles, TextStyle text, float minThickness, float maxThickness,
        int smoothingPasses )
    {
        if ( !Enum.IsDefined( current ) ||
             smoothingPasses is < 0 or > 6 ||
             styles.Count !=
             Enum.GetValues<Tool>( )
                 .Length ||
             styles.Any( pair =>
                 !Enum.IsDefined( pair.Key ) || pair.Value.Width <= 0 || !Enum.IsDefined( pair.Value.Cap ) || !Enum.IsDefined( pair.Value.Join ) ) ||
             string.IsNullOrWhiteSpace( text.Family ) ||
             !float.IsFinite( text.Size ) ||
             text.Size is < 8 or > 200 ||
             text.Weight is < 100 or > 900 ||
             !Enum.IsDefined( text.Align ) )
        {
            throw new ArgumentException( "Invalid tool snapshot." );
        }

        return Create( minThickness: minThickness, maxThickness: maxThickness, text: text ) with
        {
            Styles = styles,
            CurrentTool = current,
            SmoothingPasses = smoothingPasses
        };
    }

    public ToolSettings WithStyles( ImmutableDictionary<Tool, Style> styles )
    {
        var valid = FromSnapshot( CurrentTool, styles, Text, MinThickness, MaxThickness, SmoothingPasses );

        return this with { Styles = valid.Styles };
    }

    public ToolSettings WithStyle( Tool tool, Style style )
    {
        if ( !Styles.ContainsKey( tool ) )
        {
            throw new ArgumentOutOfRangeException( nameof( tool ) );
        }

        return this with { Styles = Styles.SetItem( tool, style with { Width = Math.Clamp( style.Width, MinThickness, MaxThickness ) } ) };
    }
}

/// <summary>
/// A callout's colour is its badge, as Wayscriber's numbered markers have one colour: a picked colour sets the fill too while the badge
/// is filled, and the ring then draws as the contrasting outline.
/// </summary>
public static class CalloutColor
{
    /// <summary>A tool's default style after a picked colour: the Callout tool's badge follows it, every other tool's outline.</summary>
    public static Style Recolored( Tool tool, Style style, Rgba color ) => tool == Tool.Callout ? Recolored( style, color ) : style with { Stroke = color };

    public static Style Recolored( Style style, Rgba color ) => style with { Stroke = color, Fill = style.Fill is null ? null : color };
}

public sealed record ToolPreset( Guid Id, string Name, Tool Tool, Style Style, TextStyle Text );

public static class BuiltInStyles
{
    /// <summary>The first built-in palette: the six colours this app has always shipped.</summary>
    public const string DefaultPaletteName = "Wayscriber";

    /// <summary>The second built-in palette: the eleven labelled colours of Wayscriber 0.9, the Rust app this version replaces.</summary>
    public const string Wayscriber09PaletteName = "Wayscriber 0.9";

    public static ImmutableArray<ToolPreset> Presets { get; } =
    [
        new( new Guid( "3afc66be-29c1-4de8-aaf7-a629f9b63c21" ), "Highlighter", Tool.Highlighter,
            new Style( new Rgba( 255, 230, 70 ), 18, null, 0.35f, LineCap.Round, LineJoin.Round ), new TextStyle( FontNames.Sans, 20 ) )
    ];

    public static ImmutableArray<ColorPalette> Palettes { get; } =
    [
        new( DefaultPaletteName, [.. new[] { "red", "green", "blue", "yellow", "orange", "pink" }.Select( DrawingColors.Named )] ),
        new( Wayscriber09PaletteName,
        [
            .. QuickColorSlots.Shipped,
            new( 0, 255, 255 ), new( 153, 102, 204 ), new( 102, 102, 102 )
        ],
        ["Red", "Green", "Blue", "Yellow", "Orange", "Pink", "White", "Black", "Cyan", "Purple", "Gray"] )
    ];
}

/// <summary>
/// The quick colours as slots, after Wayscriber's <c>drawing.quick_colors</c>: the colour keys choose the first eight colours of the palette
/// shown, as Red, Green, Blue, Yellow, Orange, Pink, White and Black in that order, and the toolbar shows at most the first 24. A key past
/// the end of a shorter palette keeps the colour Wayscriber ships for its slot, which is also what Default in the swatch's picker loads.
/// </summary>
public static class QuickColorSlots
{
    /// <summary>How many slots the colour keys choose.</summary>
    public const int KeyedCount = 8;

    /// <summary>How many quick colours the toolbar shows, as Wayscriber's <c>QUICK_COLOR_RENDER_LIMIT</c>.</summary>
    public const int ShownLimit = 24;

    /// <summary>The colour Wayscriber ships for each keyed slot: the colour its key always set before the keys followed the palette.</summary>
    public static ImmutableArray<Rgba> Shipped { get; } =
    [
        DrawingColors.Named( LocalNames.Red ), DrawingColors.Named( LocalNames.Green ), DrawingColors.Named( LocalNames.Blue ),
        DrawingColors.Named( LocalNames.Yellow ), DrawingColors.Named( LocalNames.Orange ), DrawingColors.Named( LocalNames.Pink ),
        DrawingColors.Named( LocalNames.White ), DrawingColors.Named( LocalNames.Black )
    ];

    /// <summary>The colour shipped for a slot, or none for a slot past the keyed ones, which only a palette of its own gives.</summary>
    public static Rgba? ShippedColor( int slot ) => slot >= 0 && slot < KeyedCount ? Shipped[slot] : null;

    /// <summary>The colour a key's slot chooses from <paramref name="palette"/>, or the colour shipped for it past the palette's end.</summary>
    public static Rgba Keyed( ColorPalette palette, int slot ) => slot < palette.Colors.Length ? palette.Colors[slot] : Shipped[slot];

    /// <summary>How many of a palette's colours the toolbar shows.</summary>
    public static int ShownCount( ColorPalette palette ) => Math.Min( palette.Colors.Length, ShownLimit );
}

public static class DrawingColors
{
    public static Rgba Named( string name ) => name.ToLowerInvariant( ) switch
    {
        LocalNames.Red => new( 255, 64, 64 ),
        LocalNames.Green => new( 67, 217, 81 ),
        LocalNames.Blue => new( 64, 156, 255 ),
        LocalNames.Yellow => new( 255, 214, 10 ),
        LocalNames.Orange => new( 255, 149, 0 ),
        LocalNames.Pink => new( 255, 64, 255 ),
        LocalNames.Purple => new( 175, 82, 222 ),
        LocalNames.White => new( 255, 255, 255 ),
        LocalNames.Black => new( 0, 0, 0 ),
        _ => new( 255, 64, 64 )
    };
}

file static class LocalNames
{
    internal const string Black = "black";

    internal const string Blue = "blue";

    internal const string Green = "green";

    internal const string Orange = "orange";

    internal const string Pink = "pink";

    internal const string Purple = "purple";

    internal const string Red = "red";

    internal const string White = "white";

    internal const string Yellow = "yellow";
}
