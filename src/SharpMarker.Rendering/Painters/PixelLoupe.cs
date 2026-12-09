using System.Runtime.InteropServices;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Capture;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>
/// Paints wayscriber's pixel loupe, shared by the region picker and the eyedropper. The picker's reads the canvas under the chrome, as its
/// screenshot crops it; the eyedropper's reads the frame as composed, as its click does. Either shows only where the pixel under the pointer
/// is opaque. Its paints, its pixel buffer and the last hex code are kept, so painting a loupe again over the same colour allocates nothing.
/// </summary>
internal sealed class PixelLoupe : IDisposable
{
    private const byte BorderAlpha = 166;

    internal bool Light { get; set; }

    private ChromePalette Palette => Light ? ChromePalette.Light : ChromePalette.Dark;

    private static readonly SKSamplingOptions Pixelated = new( SKFilterMode.Nearest, SKMipmapMode.None );

    private const float SwatchSide = 14;

    /// <summary>The space between the grid and the swatch below it, and between the swatch and its hex code.</summary>
    private const float SwatchGap = 5;

    private const float HexGap = 7;

    private const float HexFontSize = 12;

    private const int HexWeight = 700;

    /// <summary>The white ring around the middle cell; the black ring inside it is half as wide and this far in.</summary>
    private const float RingWidth = 2;

    private const float BorderInset = 0.5f;

    private const int BytesPerPixel = sizeof( uint );

    private const int AlphaShift = 24;

    private readonly SkiaTextLayoutEngine _text;

    private readonly SKPaint _paint = new( );

    /// <summary>The pixels around the pointer, one per cell, read again for each paint; the image over them draws them magnified at once.</summary>
    private readonly SKBitmap _cells = new( new SKImageInfo( LoupeVisual.Pixels, LoupeVisual.Pixels, SKColorType.Bgra8888, SKAlphaType.Premul ) );

    private readonly SKImage _cellImage;

    private readonly TextStyle _hexStyle = new( FontNames.Sans, HexFontSize, HexWeight );

    private (SKColor Color, string? Hex) _hex;

    /// <summary>The colour shown under the pointer, which the swatch shows and the hex code names.</summary>
    private SKColor _named;

    internal PixelLoupe( SkiaTextLayoutEngine text )
    {
        _text = text;
        _cellImage = SKImage.FromPixels( _cells.Info, _cells.GetPixels( ), _cells.RowBytes );
    }

    /// <summary>
    /// Paints the region picker's loupe in <paramref name="panel"/>, in logical pixels on a canvas scaled by <paramref name="scale"/>: each cell
    /// one pixel of the canvas under the chrome, read from <paramref name="raster"/> around the pointer and shown as a canvas colour profile
    /// displays it. <paramref name="sourceTransform"/> maps the raster's pixels to the target's while a view moves.
    /// </summary>
    internal void PaintCanvas( SKCanvas canvas, SKImage raster, Rect2 panel, LoupeVisual visual, float scale, SKMatrix sourceTransform,
        InkColors colors )
    {
        if ( !sourceTransform.TryInvert( out var inverse ) )
        {
            return;
        }

        var middle = inverse.MapPoint( visual.Pointer.X * scale, visual.Pointer.Y * scale );
        if ( !TryReadCells( raster, ( int ) MathF.Floor( middle.X ), ( int ) MathF.Floor( middle.Y ) ) )
        {
            return;
        }

        if ( CanvasProfile( colors ) is { } profile )
        {
            MapCells( profile );
        }

        PaintPanel( canvas, panel, colors );
    }

    /// <summary>
    /// Paints the eyedropper's loupe in <paramref name="panel"/>: each cell one pixel of <paramref name="screen"/>, the frame as composed so
    /// far, canvas, chrome and colour profile included, which is what the eyedropper's click reads.
    /// </summary>
    internal void PaintScreen( SKCanvas canvas, SKBitmap screen, Rect2 panel, LoupeVisual visual, float scale, InkColors colors )
    {
        if ( TryReadCells( screen, ( int ) MathF.Floor( visual.Pointer.X * scale ), ( int ) MathF.Floor( visual.Pointer.Y * scale ) ) )
        {
            PaintPanel( canvas, panel, colors );
        }
    }

    /// <summary>
    /// The panel over the frame as composed: the cells, the middle pixel's swatch and hex code, the rings and the border. It is painted after
    /// any colour profile has mapped the frame, so where the profile maps chrome, the loupe maps its own colours, and nothing maps the cells
    /// again.
    /// </summary>
    private void PaintPanel( SKCanvas canvas, Rect2 panel, InkColors colors )
    {
        var chrome = ChromeProfile( colors );
        var grid = Grid( panel );
        var swatch = Swatch( panel );
        _named = new( MiddlePixel( ) );
        _paint.Style = SKPaintStyle.Fill;
        _paint.Color = Mapped( Palette.LoupePanel, chrome );
        canvas.DrawRect( RenderPrimitives.Rect( panel ), _paint );
        _paint.Color = SKColors.Black;
        canvas.DrawImage( _cellImage, grid, Pixelated, _paint );
        _paint.Color = _named;
        canvas.DrawRect( swatch, _paint );
        Rings( canvas, grid, chrome );
        HexCode( canvas, swatch, chrome );

        _paint.Style = SKPaintStyle.Stroke;
        _paint.StrokeWidth = 1;
        _paint.Color = Mapped( Palette.Edge.WithAlpha( BorderAlpha ), chrome );
        canvas.DrawRect( panel.Left + BorderInset, panel.Top + BorderInset, panel.Width - 2 * BorderInset, panel.Height - 2 * BorderInset, _paint );
        _paint.Style = SKPaintStyle.Fill;
    }

    /// <summary>Where the magnified cells are drawn in a loupe's panel.</summary>
    private static SKRect Grid( Rect2 panel ) =>
        SKRect.Create( panel.Left + LoupeVisual.Padding, panel.Top + LoupeVisual.Padding, LoupeVisual.GridSize, LoupeVisual.GridSize );

    /// <summary>Where the middle pixel's swatch is drawn, below the grid.</summary>
    private static SKRect Swatch( Rect2 panel ) => SKRect.Create( Grid( panel ).Left, Grid( panel ).Bottom + SwatchGap, SwatchSide, SwatchSide );

    /// <summary>The profile the canvas is displayed through, if any.</summary>
    private static RenderColorProfile? CanvasProfile( InkColors colors ) =>
        colors is { ApplyToCanvas: true, Mapping: { IsEmpty: false } profile } ? profile : null;

    /// <summary>The profile chrome is displayed through, if any, which the loupe applies to its own colours.</summary>
    private static RenderColorProfile? ChromeProfile( InkColors colors ) =>
        colors is { ApplyToUi: true, Mapping: { IsEmpty: false } profile } ? profile : null;

    /// <summary>A colour of the loupe's own, as a profile that maps chrome shows it, keeping its opacity.</summary>
    private static SKColor Mapped( SKColor color, RenderColorProfile? profile ) =>
        profile is null ? color : new SKColor( profile.Remap( ( uint ) color.WithAlpha( byte.MaxValue ) ) ).WithAlpha( color.Alpha );

    /// <summary>
    /// Reads the pixels around (<paramref name="x"/>, <paramref name="y"/>) into the cells and answers whether the one there is opaque, where a
    /// click takes the overlay's own pixel. Cells beyond the source, or that the desktop shows through, are cleared, so the panel shows there.
    /// </summary>
    private bool TryReadCells( SKImage source, int x, int y ) =>
        Window( x, y, source.Width, source.Height ) is { } window &&
        source.ReadPixels( window.Info, _cells.GetPixels( ) + window.Offset, _cells.RowBytes, window.Read.Left, window.Read.Top ) &&
        TryKeepOpaqueCells( window.Read, x, y );

    /// <summary>The same from the frame being composed, copied straight from its pixels, which are in the cells' format or with red and blue swapped.</summary>
    private bool TryReadCells( SKBitmap source, int x, int y )
    {
        if ( source.ColorType is not (SKColorType.Bgra8888 or SKColorType.Rgba8888) || Window( x, y, source.Width, source.Height ) is not { } window )
        {
            return false;
        }

        var from = MemoryMarshal.Cast<byte, uint>( source.GetPixelSpan( ) );
        var to = CellPixels( );
        var fromStride = source.RowBytes / BytesPerPixel;
        var toStride = _cells.RowBytes / BytesPerPixel;
        var swap = source.ColorType == SKColorType.Rgba8888;
        for ( var row = 0; row < window.Read.Height; row++ )
        {
            for ( var column = 0; column < window.Read.Width; column++ )
            {
                var pixel = from[(window.Read.Top + row) * fromStride + window.Read.Left + column];
                to[window.Offset / BytesPerPixel + row * toStride + column] = swap ? ProfileComposite.SwapRedBlue( pixel ) : pixel;
            }
        }

        return TryKeepOpaqueCells( window.Read, x, y );
    }

    /// <summary>
    /// Clears the cells and answers which part of a source <paramref name="width"/> by <paramref name="height"/> they read, where in them it
    /// goes and in what format; none where the cells lie wholly outside the source.
    /// </summary>
    private (SKImageInfo Info, int Offset, SKRectI Read)? Window( int x, int y, int width, int height )
    {
        _cells.Erase( SKColors.Transparent );
        var half = LoupeVisual.Pixels / 2;
        var wanted = SKRectI.Create( x - half, y - half, LoupeVisual.Pixels, LoupeVisual.Pixels );
        var read = SKRectI.Intersect( wanted, SKRectI.Create( 0, 0, width, height ) );
        if ( read.IsEmpty )
        {
            return null;
        }

        var offset = (read.Top - wanted.Top) * _cells.RowBytes + (read.Left - wanted.Left) * BytesPerPixel;

        return (new SKImageInfo( read.Width, read.Height, SKColorType.Bgra8888, SKAlphaType.Premul ), offset, read);
    }

    /// <summary>Clears the cells the desktop shows through and answers whether the one under the pointer stays.</summary>
    private bool TryKeepOpaqueCells( SKRectI read, int x, int y )
    {
        ClearSeeThrough( );

        return read.Contains( x, y ) && IsOpaque( MiddlePixel( ) );
    }

    private Span<uint> CellPixels( ) => MemoryMarshal.Cast<byte, uint>( _cells.GetPixelSpan( ) );

    /// <summary>The middle cell's pixel, premultiplied ARGB as the colour profile maps it.</summary>
    private uint MiddlePixel( ) => CellPixels( )[LoupeVisual.Pixels / 2 * (_cells.RowBytes / BytesPerPixel) + LoupeVisual.Pixels / 2];

    /// <summary>Maps every cell as the canvas profile maps the displayed canvas, so the cells show what is displayed.</summary>
    private void MapCells( RenderColorProfile profile )
    {
        var pixels = CellPixels( );
        for ( var index = 0; index < pixels.Length; index++ )
        {
            pixels[index] = profile.Remap( pixels[index] );
        }
    }

    private static bool IsOpaque( uint pixel ) => pixel >> AlphaShift == byte.MaxValue;

    /// <summary>Clears the cells the overlay does not cover opaquely, where the click would read the desktop through it, so the panel shows.</summary>
    private void ClearSeeThrough( )
    {
        var pixels = CellPixels( );
        for ( var index = 0; index < pixels.Length; index++ )
        {
            if ( !IsOpaque( pixels[index] ) )
            {
                pixels[index] = 0;
            }
        }
    }

    /// <summary>A white ring around the middle cell, the pixel under the pointer, with a black ring inside it, as wayscriber outlines it.</summary>
    private void Rings( SKCanvas canvas, SKRect grid, RenderColorProfile? chrome )
    {
        var middle = LoupeVisual.Pixels / 2 * LoupeVisual.Cell;
        var cell = SKRect.Create( grid.Left + middle, grid.Top + middle, LoupeVisual.Cell, LoupeVisual.Cell );
        _paint.Style = SKPaintStyle.Stroke;
        _paint.StrokeWidth = RingWidth;
        _paint.Color = Mapped( SKColors.White, chrome );
        canvas.DrawRect( cell, _paint );
        _paint.StrokeWidth = RingWidth / 2;
        _paint.Color = Mapped( SKColors.Black, chrome );
        canvas.DrawRect( SKRect.Inflate( cell, -RingWidth, -RingWidth ), _paint );
        _paint.Style = SKPaintStyle.Fill;
    }

    /// <summary>The hex code of the colour the canvas displays under the pointer, beside its <paramref name="swatch"/>.</summary>
    private void HexCode( SKCanvas canvas, SKRect swatch, RenderColorProfile? chrome )
    {
        var color = _named;
        if ( _hex.Hex is null || _hex.Color != color )
        {
            _hex = (color, $"#{color.Red:X2}{color.Green:X2}{color.Blue:X2}");
        }

        var layout = _text.Layout( _hex.Hex, _hexStyle, null );
        _paint.Color = Mapped( Palette.Ink, chrome );
        _text.Draw( canvas, _hex.Hex, _hexStyle, null, new( swatch.Right + HexGap, swatch.MidY - layout.Size.Height / 2 ), _paint );
    }

    public void Dispose( )
    {
        _cellImage.Dispose( );
        _cells.Dispose( );
        _paint.Dispose( );
    }
}
