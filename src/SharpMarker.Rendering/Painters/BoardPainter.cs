using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>
/// Paints a board: its colour, then its paper. The screen, page thumbnails, PDF pages, exports and the redaction backdrop all paint boards
/// here, so they always agree. Paper is drawn in the board's own units from its origin, so it moves and zooms with what is drawn on it, and
/// its lines stay one device pixel wide at any zoom or output scale on a canvas scaled alike both ways, as every canvas that paints a board is.
/// </summary>
internal static class BoardPainter
{
    private const float LineAlpha = 0.18f;

    private const float DotAlpha = 0.28f;

    private const float DotRadius = 1.25f;

    /// <summary>
    /// Paper finer than this, in device pixels, would only tint the board, and is left out: never on the screen, where paper is at least 8
    /// pixels apart, but in a thumbnail or a page shrunk to fit.
    /// </summary>
    private const float FinestSpacing = 4;

    /// <summary>
    /// Paper that repeats within this many device pixels either way is drawn once as a tile and repeated, as drawing every line and dot of a
    /// dense paper over a large screen would take many frames' time; sparser paper has few lines and dots in view, and each is drawn.
    /// </summary>
    private const double TiledPeriod = 256;

    /// <summary>The fewest pixels a repeated tile spans either way, as repeating a small one costs more for each pixel.</summary>
    private const double SmallestTile = 128;

    /// <summary>The most pixels a repeated tile spans either way.</summary>
    private const double LargestTile = 1024;

    /// <summary>About how many device pixels one placement of a repeated tile covers either way, a band of the board at a time.</summary>
    private const double Band = 2048;

    /// <summary>How far, in device pixels, a repeated tile may stray across a band from where the pattern belongs, beyond its placement.</summary>
    private const double Drift = 0.25;

    private static readonly double Column = Math.Sqrt( 3 ) / 2;

    /// <summary>An isometric grid's lines, at 30° below and above the horizontal.</summary>
    private static readonly double[] Slopes = [-1 / Math.Sqrt( 3 ), 1 / Math.Sqrt( 3 )];

    /// <summary>
    /// Paints a backdrop's colour and paper over <paramref name="area"/>, in the canvas's units, and nowhere else, or, without one, over
    /// everything the canvas shows, as a board has no edge. A backdrop without a colour paints nothing. A small canvas, such as a thumbnail's,
    /// may ask for its paper to be drawn line by line without <paramref name="repeat"/>, where a tile would be larger than the canvas. A
    /// canvas whose pixels are kept and moved by whole pixels gives <paramref name="origin"/>, where the board's origin lies in them, in
    /// device pixels, so repeated paper is placed from it exactly rather than from the canvas's own translation, which its single precision
    /// leaves a little off whole pixels after such a move.
    /// </summary>
    /// <param name="tiles">A raster cache opts into opaque dot tiles; without it, exports keep their original reader compositing.</param>
    internal static void Paint( SKCanvas canvas, Backdrop backdrop, SKRect? area = null, bool repeat = true, (double X, double Y)? origin = null,
        PaperTiles? tiles = null )
    {
        if ( backdrop.Color is not { } color )
        {
            return;
        }

        using ( var fill = new SKPaint { Color = RenderPrimitives.Color( color ) } )
        {
            if ( area is { } rect )
            {
                canvas.DrawRect( rect, fill );
            }
            else
            {
                canvas.DrawPaint( fill );
            }
        }

        if ( backdrop.Paper.Kind == PaperKind.Plain )
        {
            return;
        }

        canvas.Save( );
        if ( area is { } limit )
        {
            canvas.ClipRect( limit );
        }

        var shown = canvas.LocalClipBounds;
        if ( !shown.IsEmpty )
        {
            PaintPaper( canvas, color, backdrop.Paper, shown, repeat, origin, tiles );
        }

        canvas.Restore( );
    }

    /// <summary>
    /// The paper's lines or dots over <paramref name="area"/>, in ink that contrasts with <paramref name="color"/>: dense paper on an upright
    /// canvas repeated from a tile, other paper drawn line by line and dot by dot, which costs less than resampling a tile over every pixel
    /// would, at any spacing that shows. Which way is chosen, and where a tile goes, depend on the board and the canvas's scale alone, never
    /// on the part repainted, so a repaint matches what is already shown.
    /// </summary>
    private static void PaintPaper( SKCanvas canvas, Rgba color, Paper paper, SKRect area, bool repeat, (double X, double Y)? origin, PaperTiles? tiles )
    {
        var scale = DeviceScale( canvas.TotalMatrix );
        var spacing = ( double ) paper.Spacing;
        if ( !(spacing * scale >= FinestSpacing) )
        {
            return;
        }

        var dots = paper.Kind is PaperKind.Dots or PaperKind.IsometricDots;
        if ( dots && 2 * DotRadius * scale < 1 )
        {
            // Dots less than a pixel across, as in a thumbnail, would only tint the board too.
            return;
        }

        var ink = ( byte ) (color.Brightness( ) * 2 > Rgba.MaximumBrightness ? 0 : 255);
        using var paint = new SKPaint
        {
            Color = new SKColor( ink, ink, ink, ( byte ) Math.Round( 255 * (dots ? DotAlpha : LineAlpha) ) ),
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = dots ? 2 * DotRadius : ( float ) (1 / scale),
            StrokeCap = dots ? SKStrokeCap.Round : SKStrokeCap.Butt
        };

        var matrix = canvas.TotalMatrix;
        if ( matrix.SkewX != 0 || matrix.SkewY != 0 || !(matrix.ScaleX > 0) || !(matrix.ScaleY > 0) )
        {
            Draw( canvas, paint, paper.Kind, spacing, area );

            return;
        }

        // Where the board's origin lies, in device pixels: given for pixels that are kept and moved, else the canvas's own translation.
        var placed = origin ?? (matrix.TransX, matrix.TransY);
        if ( !repeat || !Repeated( canvas, paint, paper.Kind, spacing, area, placed, tiles, color ) )
        {
            Anchored( canvas, paint, paper.Kind, spacing, area, placed );
        }
    }

    /// <summary>
    /// Draws each line or dot of the paper on an upright canvas from a point near the area a whole number of periods from the board's origin,
    /// put at its device position worked out in double precision from <paramref name="origin"/>: the numbers drawn stay small, and the paper
    /// lies where the board puts it however far the board was moved.
    /// </summary>
    private static void Anchored( SKCanvas canvas, SKPaint paint, PaperKind kind, double spacing, SKRect area, (double X, double Y) origin )
    {
        var matrix = canvas.TotalMatrix;
        var period = Period( kind, spacing );

        // The part of the board the area shows on the device, with the board's origin where it is given.
        var shown = matrix.MapRect( area );
        var left = (shown.Left - origin.X) / matrix.ScaleX;
        var top = (shown.Top - origin.Y) / matrix.ScaleY;
        var right = (shown.Right - origin.X) / matrix.ScaleX;
        var bottom = (shown.Bottom - origin.Y) / matrix.ScaleY;
        var anchorX = Math.Floor( left / period.X ) * period.X;
        var anchorY = Math.Floor( top / period.Y ) * period.Y;
        canvas.Save( );
        canvas.SetMatrix( new SKMatrix( matrix.ScaleX, 0, ( float ) (origin.X + matrix.ScaleX * anchorX), 0, matrix.ScaleY,
            ( float ) (origin.Y + matrix.ScaleY * anchorY), 0, 0, 1 ) );

        Draw( canvas, paint, kind, spacing,
            new SKRect( ( float ) (left - anchorX), ( float ) (top - anchorY), ( float ) (right - anchorX), ( float ) (bottom - anchorY) ) );

        canvas.Restore( );
    }

    /// <summary>
    /// Repeats a tile of a few periods that spans a whole number of device pixels pixel for pixel, which is several times quicker than
    /// resampling it, one band of the board at a time, each placed on the whole pixel nearest its edge: every line and dot is within half a
    /// pixel of where it belongs, as nearest sampling would put it anyway, and a quarter more across the band. The bands are fixed on the
    /// board, so moving it by whole pixels moves every placement with it. Only for dense paper on a canvas drawn upright, where such a tile
    /// exists; <paramref name="origin"/> is where the board's origin lies, in device pixels.
    /// </summary>
    private static bool Repeated( SKCanvas canvas, SKPaint paint, PaperKind kind, double spacing, SKRect area, (double X, double Y) origin,
        PaperTiles? tiles, Rgba color )
    {
        var matrix = canvas.TotalMatrix;
        var scaleX = ( double ) matrix.ScaleX;
        var scaleY = ( double ) matrix.ScaleY;
        var period = Period( kind, spacing );
        if ( period.X * scaleX > TiledPeriod || period.Y * scaleY > TiledPeriod )
        {
            return false;
        }

        var across = Periods( period.X * scaleX );
        var down = Periods( period.Y * scaleY );
        if ( across == 0 || down == 0 )
        {
            return false;
        }

        var size = (X: across * period.X, Y: down * period.Y);
        var pixels = new SKSizeI( ( int ) Math.Round( size.X * scaleX ), ( int ) Math.Round( size.Y * scaleY ) );

        SKColor? ground = CanBakeDotGround( kind, color, tiles ) ? RenderPrimitives.Color( color ) : null;
        var key = new PaperTiles.Key( kind, spacing, paint.Color, paint.StrokeWidth, size, pixels, ground );
        var tile = KeptTile( paint, key, tiles );
        using var owned = tiles is null ? tile : null;
        var band = (X: Math.Max( 1, Math.Floor( Band / (size.X * scaleX) ) ) * size.X, Y: Math.Max( 1, Math.Floor( Band / (size.Y * scaleY) ) ) * size.Y);
        var shown = matrix.MapRect( area );
        var translateX = origin.X;
        var translateY = origin.Y;
        using var repeated = new SKPaint( );
        canvas.Save( );
        canvas.ResetMatrix( );
        for ( var row = Math.Floor( (shown.Top - translateY) / scaleY / band.Y ); row * band.Y * scaleY + translateY < shown.Bottom; row++ )
        {
            var top = row * band.Y * scaleY + translateY;
            var bottom = (row + 1) * band.Y * scaleY + translateY;
            for ( var column = Math.Floor( (shown.Left - translateX) / scaleX / band.X ); column * band.X * scaleX + translateX < shown.Right; column++ )
            {
                var left = column * band.X * scaleX + translateX;
                var right = (column + 1) * band.X * scaleX + translateX;

                // Half a pixel up rounds the same way wherever the band is, so a move by whole pixels moves every placement by them.
                var placed = SKMatrix.CreateTranslation( ( float ) Math.Floor( left + 0.5 ), ( float ) Math.Floor( top + 0.5 ) );
                using var shader = tile.ToShader( SKShaderTileMode.Repeat, SKShaderTileMode.Repeat, new SKSamplingOptions( SKFilterMode.Nearest ), placed );
                repeated.Shader = shader;
                canvas.DrawRect(
                    new SKRect( ( float ) Math.Max( left, shown.Left ), ( float ) Math.Max( top, shown.Top ), ( float ) Math.Min( right, shown.Right ),
                        ( float ) Math.Min( bottom, shown.Bottom ) ), repeated );
            }
        }

        canvas.Restore( );

        return true;
    }

    /// <summary>Only cached raster dots bake their opaque ground. Lines and PDF readers keep their original alpha compositing.</summary>
    private static bool CanBakeDotGround( PaperKind kind, Rgba color, PaperTiles? tiles )
    {
        return tiles is not null && color.A == byte.MaxValue && kind is PaperKind.Dots or PaperKind.IsometricDots;
    }

    /// <summary>The tile <paramref name="tiles"/> keeps for this paper and pixel size, made and kept there first if need be, or a new one without.</summary>
    private static SKImage KeptTile( SKPaint paint, PaperTiles.Key key, PaperTiles? tiles )
    {
        if ( tiles?.Find( key ) is { } kept )
        {
            return kept;
        }

        var tile = Tile( paint, key );
        tiles?.Keep( key, tile );

        return tile;
    }

    /// <summary>A tile of the keyed pattern, board span, pixel size and optional opaque ground.</summary>
    private static SKImage Tile( SKPaint paint, PaperTiles.Key key )
    {
        // In the platform's own pixel order: repeating a tile in another order converts every pixel and takes many times as long.
        var pixels = key.Pixels;
        var size = key.Size;
        var alpha = key.Ground is null ? SKAlphaType.Premul : SKAlphaType.Opaque;
        using var surface = SKSurface.Create( new SKImageInfo( pixels.Width, pixels.Height, SKImageInfo.PlatformColorType, alpha ) );

        // An opaque board is baked into its tile so repeating it copies pixels instead of blending the whole viewport.
        surface.Canvas.Clear( key.Ground ?? SKColors.Transparent );
        surface.Canvas.Scale( ( float ) (pixels.Width / size.X), ( float ) (pixels.Height / size.Y) );
        Draw( surface.Canvas, paint, key.Kind, key.Spacing, SKRect.Create( ( float ) size.X, ( float ) size.Y ) );

        return surface.Snapshot( );
    }

    /// <summary>How far the pattern goes before it repeats, in board units: an isometric pattern repeats every two of its columns across.</summary>
    private static (double X, double Y) Period( PaperKind kind, double spacing ) =>
        (kind is PaperKind.IsometricLines or PaperKind.IsometricDots ? 2 * Column * spacing : spacing, spacing);

    /// <summary>
    /// How many periods of <paramref name="period"/> device pixels side by side make a tile that, repeated pixel for pixel across a band and
    /// the tile beyond it, strays less than <see cref="Drift"/> from where the pattern belongs; none when no tile up to the largest does.
    /// </summary>
    private static int Periods( double period )
    {
        for ( var count = ( int ) Math.Ceiling( SmallestTile / period ); count * period <= LargestTile; count++ )
        {
            var span = count * period;
            if ( Math.Abs( span - Math.Round( span ) ) / span * (Band + 2 * span) < Drift )
            {
                return count;
            }
        }

        return 0;
    }

    /// <summary>Each line or dot of the paper over <paramref name="area"/>, and those just beyond it that reach into it.</summary>
    private static void Draw( SKCanvas canvas, SKPaint paint, PaperKind kind, double spacing, SKRect area )
    {
        var column = Column * spacing;
        switch ( kind )
        {
            case PaperKind.Dots:
                Lattice( canvas, paint, area, 0, spacing, 0,
                    spacing );

                break;
            case PaperKind.IsometricDots:
                // A triangular lattice: every other column is half a step lower.
                Lattice( canvas, paint, area, 0, 2 * column, 0,
                    spacing );

                Lattice( canvas, paint, area, column, 2 * column, spacing / 2,
                    spacing );

                break;
            default:
                using ( var builder = new SKPathBuilder( ) )
                {
                    Lines( builder, kind, area, spacing, column );
                    using var path = builder.Detach( );
                    canvas.DrawPath( path, paint );
                }

                break;
        }
    }

    /// <summary>A grid's squares, ruled lines, or an isometric grid's verticals and its lines at 30° each way, as one path.</summary>
    private static void Lines( SKPathBuilder path, PaperKind kind, SKRect area, double spacing, double column )
    {
        var left = area.Left - 1d;
        var top = area.Top - 1d;
        var right = area.Right + 1d;
        var bottom = area.Bottom + 1d;
        if ( kind is PaperKind.Grid or PaperKind.IsometricLines )
        {
            var step = kind == PaperKind.Grid ? spacing : column;
            for ( var index = First( left, step ); index * step <= right; index++ )
            {
                path.MoveTo( ( float ) (index * step), ( float ) top );
                path.LineTo( ( float ) (index * step), ( float ) bottom );
            }
        }

        if ( kind is PaperKind.Grid or PaperKind.Lines )
        {
            for ( var index = First( top, spacing ); index * spacing <= bottom; index++ )
            {
                path.MoveTo( ( float ) left, ( float ) (index * spacing) );
                path.LineTo( ( float ) right, ( float ) (index * spacing) );
            }
        }

        if ( kind != PaperKind.IsometricLines )
        {
            return;
        }

        // y = slope · x + intercept, one line every spacing of intercept, for those that cross the area.
        foreach ( var slope in Slopes )
        {
            var low = top - Math.Max( slope * left, slope * right );
            var high = bottom - Math.Min( slope * left, slope * right );
            for ( var index = First( low, spacing ); index * spacing <= high; index++ )
            {
                path.MoveTo( ( float ) left, ( float ) (slope * left + index * spacing) );
                path.LineTo( ( float ) right, ( float ) (slope * right + index * spacing) );
            }
        }
    }

    /// <summary>Dots at (x0 + i·xStep, y0 + j·yStep) over the area, a row at a time from one array.</summary>
    private static void Lattice( SKCanvas canvas, SKPaint paint, SKRect area, double x0, double xStep, double y0, double yStep )
    {
        var left = ( double ) area.Left - DotRadius;
        var top = ( double ) area.Top - DotRadius;
        var right = ( double ) area.Right + DotRadius;
        var bottom = ( double ) area.Bottom + DotRadius;
        var first = First( left - x0, xStep );
        var count = ( int ) Math.Max( 0, Math.Floor( (right - x0) / xStep ) - first + 1 );
        if ( count == 0 )
        {
            return;
        }

        var row = new SKPoint[count];
        for ( var index = First( top - y0, yStep ); y0 + index * yStep <= bottom; index++ )
        {
            var y = ( float ) (y0 + index * yStep);
            for ( var dot = 0; dot < count; dot++ )
            {
                row[dot] = new( ( float ) (x0 + (first + dot) * xStep), y );
            }

            canvas.DrawPoints( SKPointMode.Points, row, paint );
        }
    }

    /// <summary>The first index whose line or dot is at or after <paramref name="start"/>, below zero as well, where truncating would not be.</summary>
    private static long First( double start, double step ) => ( long ) Math.Ceiling( start / step );

    /// <summary>How many device pixels a unit of the canvas spans, the smaller of its two axes.</summary>
    private static double DeviceScale( SKMatrix matrix ) =>
        Math.Min( Math.Sqrt( matrix.ScaleX * matrix.ScaleX + matrix.SkewY * matrix.SkewY ),
            Math.Sqrt( matrix.SkewX * matrix.SkewX + matrix.ScaleY * matrix.ScaleY ) );

    /// <summary>
    /// What is painted under a background image: a picture's underlay, with the board's paper when it takes the board's colour, nothing when
    /// it has none, or black under a frozen desktop.
    /// </summary>
    /// <param name="tiles">The paper tiles to repeat, on the owner thread; none for banded painting on workers.</param>
    internal static void PaintUnderlay( SKCanvas canvas, Backdrop background, (double X, double Y)? origin = null, PaperTiles? tiles = null )
    {
        // The clip is the visible source even after panning, zooming or fitting content away from the scene's origin.
        if ( background.Picture is null )
        {
            using var black = new SKPaint { Color = SKColors.Black };
            canvas.DrawPaint( black );

            return;
        }

        Paint( canvas, background, origin: origin, tiles: tiles );
    }

    /// <summary>
    /// Where a background image stands in the scene: a picture in its stored frame, and a frozen desktop over its own monitor's part of the
    /// canvas, so that it stays under the drawing on any monitor and at any zoom.
    /// </summary>
    internal static SKRect ImageDestination( ImageBackground? image, Viewport viewport )
    {
        if ( image is null )
        {
            return RenderPrimitives.Rect( viewport.DesktopArea );
        }

        if ( image.Frame is not { } frame )
        {
            throw new ArgumentException( "Image backgrounds require a stored document frame.", nameof( image ) );
        }

        return RenderPrimitives.Rect( frame );
    }
}
