using System.Collections.Immutable;
using SharpMarker.Domain;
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

/// <summary>
/// A 400 × 300 page with a rectangle and an ellipse redaction, over a desktop or picture in three versions. The hidden changes stay at
/// least 10 units inside each redaction, clear of its antialiased edge and its border.
/// </summary>
internal static class RedactedPage
{
    public const int Width = 400;

    public const int Height = 300;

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
