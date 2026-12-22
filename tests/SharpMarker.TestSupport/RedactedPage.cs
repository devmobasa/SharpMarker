using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SkiaSharp;

namespace SharpMarker.TestSupport;

/// <summary>Which version of what lies beneath a redacted page a test paints.</summary>
internal enum Beneath
{
    /// <summary>The pattern as it is.</summary>
    Original,

    /// <summary>The pattern changed only well inside the redactions, where nothing may show.</summary>
    Hidden,

    /// <summary>The pattern changed only outside the redactions, which an output that shows the page shows.</summary>
    Shown
}

/// <summary>What stands on a redacted page besides its redactions.</summary>
public enum RedactedMarks
{
    /// <summary>Nothing.</summary>
    None,

    /// <summary>Ink, pressure ink and text drawn over the redactions, whose halos look at what is beneath them.</summary>
    Above,

    /// <summary>A blur and a pixelate that the redactions cover in part.</summary>
    Filtered
}

/// <summary>
/// A page to make an output of: its shapes, the pixels of the desktop or picture beneath them, and the colours it is shown in. The pictures
/// among its shapes have pixels of their own, so that nothing hidden shows by way of them.
/// </summary>
internal sealed record RedactedContent( ImmutableArray<Shape> Shapes, byte[] Png, InkColors Colors )
{
    /// <summary>The shapes that lie wholly under a redaction that hides them, and may differ between two versions of the page.</summary>
    public ImmutableHashSet<ShapeId> Hidden { get; init; } = [];

    private static readonly byte[] Tile = ScenePngBuilder.Image( RedactedPage.TileSize, RedactedPage.TileSize, PngColor.Rgb, ScenePixels.Pattern );

    public byte[] Asset( AssetId asset ) => asset == RedactedPage.Picture ? Png : Tile;

    public AssetInfo Info( AssetId asset ) => asset == RedactedPage.Picture
        ? new( asset, "image/png", RedactedPage.Width, RedactedPage.Height, Png.Length )
        : new( asset, "image/png", RedactedPage.TileSize, RedactedPage.TileSize, Tile.Length );
}

/// <summary>
/// A 400 × 300 page with a rectangle and an ellipse redaction, over a desktop or picture in three versions. The hidden changes stay at
/// least 10 units inside each redaction, clear of its antialiased edge and its border.
/// </summary>
internal static class RedactedPage
{
    public const int Width = 400;

    public const int Height = 300;

    /// <summary>The width and height of the picture that the page's image shapes show.</summary>
    public const int TileSize = 24;

    /// <summary>What lies beneath the page, a frozen desktop or a background picture.</summary>
    public static readonly AssetId Picture = new( new string( 'b', 64 ) );

    /// <summary>The picture that the page's image shapes show.</summary>
    public static readonly AssetId TilePicture = new( new string( 'c', 64 ) );

    /// <summary>The view whose halos look at what lies beneath: under ink where it is hard to see, and under text everywhere.</summary>
    public static readonly InkColors Halos = InkColors
        .For( ColorProfile.Normal, StrokeHalo.Auto )
        .WithTextHalo( TextHaloColor.Background );

    /// <summary>How far past its area a redaction's antialiased edge and border reach.</summary>
    private const int EdgePixels = 2;

    private static readonly Rect2 Rectangle = new( 40, 40, 180, 140 );

    private static readonly Rect2 Ellipse = new( 220, 160, 340, 250 );

    /// <summary>Inside the rectangle, and inside the ellipse around its centre.</summary>
    private static readonly Rect2[] Hidden = [new( 50, 50, 170, 130 ), new( 255, 185, 305, 225 )];

    private static readonly Rect2 Shown = new( 230, 30, 370, 130 );

    public static ImmutableArray<Shape> Redactions( RedactionMode mode ) =>
    [
        Redaction( mode, RedactionAreaKind.Rectangle, Rectangle ),
        Redaction( mode, RedactionAreaKind.Ellipse, Ellipse )
    ];

    /// <summary>The page with its marks, over one version of what lies beneath.</summary>
    public static RedactedContent Content( RedactionMode mode, RedactedMarks marks, Beneath beneath )
    {
        ImmutableArray<Shape> shapes = marks switch
        {
            RedactedMarks.Above => [.. Redactions( mode ), .. Ink( )],
            RedactedMarks.Filtered => [.. Filters( ), .. Redactions( mode )],
            _ => Redactions( mode )
        };

        return new( shapes, Png( beneath ), Halos );
    }

    /// <summary>Whether a pixel lies under a redaction or its edge.</summary>
    public static bool IsUnderRedaction( int x, int y ) => Contains( Rectangle.Inflate( EdgePixels ), x, y ) || Contains( Ellipse.Inflate( EdgePixels ), x, y );

    /// <summary>What lies beneath the page, as a PNG of <see cref="Width"/> × <see cref="Height"/> pixels.</summary>
    public static byte[] Png( Beneath beneath ) => ScenePngBuilder.Image( Width, Height, PngColor.Rgb, ( x, y ) => Pixel( beneath, x, y ) );

    private static SKColor Pixel( Beneath beneath, int x, int y )
    {
        var pattern = ScenePixels.Pattern( x, y );
        if ( IsChanged( beneath, x, y ) )
        {
            return new( ( byte ) (255 - pattern.Red), ( byte ) (255 - pattern.Green), ( byte ) (255 - pattern.Blue) );
        }

        return pattern;
    }

    private static bool IsChanged( Beneath beneath, int x, int y ) => beneath switch
    {
        Beneath.Hidden => Array.Exists( Hidden, area => Contains( area, x, y ) ),
        Beneath.Shown => Contains( Shown, x, y ),
        _ => false
    };

    private static bool Contains( Rect2 area, int x, int y ) => x >= area.Left && x < area.Right && y >= area.Top && y < area.Bottom;

    /// <summary>Ink in a dark and a light colour across both redactions and beyond, once with pressure, and a text over the rectangle.</summary>
    private static ImmutableArray<Shape> Ink( ) =>
    [
        RedactedShapes.Stroke( new( 20, 60 ), new( 360, 230 ), RedactedShapes.Dark ),
        RedactedShapes.Stroke( new( 20, 100 ), new( 360, 200 ), RedactedShapes.Light ),
        RedactedShapes.PressureStroke( new( 30, 160 ), new( 330, 190 ), RedactedShapes.Dark ),
        RedactedShapes.Text( new( 60, 60 ), "Over the redaction", RedactedShapes.Dark )
    ];

    /// <summary>A blur that the rectangle covers in part, and a pixelate that the ellipse covers in part.</summary>
    private static ImmutableArray<Shape> Filters( ) =>
    [
        Redaction( RedactionMode.Blur, RedactionAreaKind.Rectangle, new( 100, 60, 260, 170 ) ),
        Redaction( RedactionMode.Pixelate, RedactionAreaKind.Rectangle, new( 250, 180, 380, 280 ) )
    ];

    private static RedactionShape Redaction( RedactionMode mode, RedactionAreaKind kind, Rect2 area ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( new( area.Left, area.Top ), 0 ),
        Style = Session
            .Create( )
            .Tools.StyleFor( Tool.Redaction ),
        Area = new( kind, new( area.Width, area.Height ) ),
        Mode = mode
    };
}
