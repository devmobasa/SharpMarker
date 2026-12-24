using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Sessions;
using SharpMarker.Rendering;
using SkiaSharp;

namespace SharpMarker.Services.Previews;

public enum StylePreviewBoard
{
    Whiteboard,
    Blackboard
}

public sealed record StylePreviewResult( RasterPixels Pixels, bool HardToSee, string Description );

/// <summary>One Settings window owns this renderer and its expensive font engine, all on its UI thread.</summary>
public sealed partial class StylePreviewRenderer : IDisposable
{
    private const float PresetMargin = 16;

    private readonly SkiaTextLayoutEngine _text = new( );

    private bool _disposed;

    public StylePreviewResult Render( AppConfig draft, StylePreviewBoard board, int width, int height, double scale, StylePreviewText text )
    {
        ObjectDisposedException.ThrowIf( _disposed, this );

        var tools = SessionDefaults.DefaultTools( draft );
        var drawing = draft.Drawing;
        var ground = Color( board );
        var colors = RenderProfileViews.StartingCanvas( draft );
        var pen = tools.StyleFor( Tool.Pen );

        var pixels = RenderScene( StylePreviewScene.Build( draft, text ), ground, width, height, scale, colors );

        var (ink, hardToSee) = PenReadability( pen, ground, colors );
        var color = ink == pen.Stroke ? drawing.DefaultColor : ink.ToHex( );
        var description = text.Describe( text.Board( board ), color, drawing.DefaultThickness, drawing.StrokeHalo );

        return new( pixels, hardToSee, description );
    }

    private static (Rgba Ink, bool HardToSee) PenReadability( Style pen, Rgba ground, InkColors colors )
    {
        var backdrop = colors.Shown( new( ground, null ) );
        var board = backdrop.Board ?? ground;
        var ink = colors.Ink( pen.Stroke, backdrop );

        var shownInk = MappedColor( ink, colors.Mapping );
        var shownBoard = MappedColor( board, colors.Mapping );
        var hardToSee = InkContrast.IsHardToSee( shownInk, shownBoard ) && !HasReadableHalo( ink, board, shownBoard, pen.Opacity, colors );

        return (shownInk, hardToSee);
    }

    private static bool HasReadableHalo( Rgba ink, Rgba board, Rgba shownBoard, float opacity, InkColors colors )
    {
        // The painter chooses and blends the halo before the canvas mapping runs.
        if ( !colors.RimmedEverywhere && !(colors.Rimmed && InkColors.Faint( ink, board )) )
        {
            return false;
        }

        var halo = InkColors.StrokeHaloOver( ink, board, opacity );
        var shownHalo = MappedColor( halo, colors.Mapping );

        return !InkContrast.IsHardToSee( shownHalo, shownBoard );
    }

    private static Rgba MappedColor( Rgba color, RenderColorProfile? profile )
    {
        if ( profile is null )
        {
            return color;
        }

        var packed = new SKColor( color.R, color.G, color.B );
        var mapped = new SKColor( profile.Remap( ( uint ) packed ) );

        return new( mapped.Red, mapped.Green, mapped.Blue, color.A );
    }

    /// <summary>A single sample crosses both plain boards. Neither a rename nor a palette edit changes these pixels.</summary>
    public RasterPixels RenderPreset( PresetSlot slot, int width, int height, double scale, StylePreviewText text, AppConfig? draft = null ) =>
        RenderSplitSample( slot, width, height, scale, text, Colors( draft?.Drawing ?? new DrawingConfig( ) ) );

    private RasterPixels RenderSplitSample( PresetSlot slot, int width, int height, double scale, StylePreviewText text, InkColors colors,
        bool repeatOnBothBoards = false )
    {
        ObjectDisposedException.ThrowIf( _disposed, this );

        var scene = StylePreviewScene.BuildPreset( slot, text );
        var (lightViewport, darkViewport) = SampleViewports( scene, width, height, repeatOnBothBoards );
        var light = RenderView( scene, BoardColors.Whiteboard, lightViewport, width, height, scale, colors );
        var dark = RenderView( scene, BoardColors.Blackboard, darkViewport, width, height, scale, colors );
        var bytes = light.Bgra.ToArray( );
        var split = light.Width / 2;
        var stride = light.Width * PreviewNames.BytesPerPixel;
        for ( var row = 0; row < light.Height; row++ )
        {
            var offset = row * stride + split * PreviewNames.BytesPerPixel;
            dark.Bgra.Span
                .Slice( offset, stride - split * PreviewNames.BytesPerPixel )
                .CopyTo( bytes.AsSpan( offset ) );
        }

        return new( light.Width, light.Height, bytes );
    }

    public RasterPixels RenderPreset( ToolPreset preset, int width, int height, double scale, StylePreviewText text, AppConfig? draft = null ) =>
        RenderPreset( new PresetSlot( preset.Tool, preset.Style, preset.Text ), width, height, scale, text, draft );

    private static InkColors Colors( DrawingConfig drawing ) => InkColors
        .For( ColorProfile.Normal, drawing.StrokeHalo )
        .WithTextHalo( drawing.TextHaloColor );

    private RasterPixels RenderScene( Scene scene, Rgba board, int width, int height, double scale, InkColors colors )
    {
        var zoom = Math.Min( width / ( float ) StylePreviewScene.Width, height / ( float ) StylePreviewScene.Height );
        var viewport = new Viewport( new( width, height ) )
        {
            Zoom = zoom,
            Pan = new( (width - StylePreviewScene.Width * zoom) / 2, (height - StylePreviewScene.Height * zoom) / 2 )
        };

        return RenderView( scene, board, viewport, width, height, scale, colors );
    }

    private (Viewport Light, Viewport Dark) SampleViewports( Scene scene, int width, int height, bool repeatOnBothBoards )
    {
        if ( !repeatOnBothBoards )
        {
            var full = PresetViewport( scene, width, height );

            return (full, full);
        }

        // Fit one sample to each half while keeping the full raster size for the split, including at fractional scales.
        var half = width / 2f;
        var left = PresetViewport( scene, half, height ) with { Size = new( width, height ) };
        var right = left with { Pan = new( left.Pan.X + half, left.Pan.Y ) };

        return (left, right);
    }

    private Viewport PresetViewport( Scene scene, float width, int height )
    {
        var kinds = KindCatalog.Create( );
        var context = new ShapeContext( _text, _ => null );
        var bounds = kinds.WorldBounds( scene.Shapes[0], context );
        for ( var index = 1; index < scene.Shapes.Length; index++ )
        {
            bounds = bounds.Union( kinds.WorldBounds( scene.Shapes[index], context ) );
        }

        var padded = bounds.Inflate( PresetMargin );
        var zoom = Math.Min( width / padded.Width, height / padded.Height );

        return new Viewport( new( width, height ) )
        {
            Zoom = zoom,
            Pan = new( width / 2f - bounds.Center.X * zoom, height / 2f - bounds.Center.Y * zoom )
        };
    }

    private RasterPixels RenderView( Scene scene, Rgba board, Viewport viewport, int width, int height, double scale, InkColors colors ) =>
        DocumentRaster.RenderPixels( scene, new( board, null ), viewport, width, height, scale, _ => null, _ => null, colors: colors, text: _text );

    private static Rgba Color( StylePreviewBoard board ) => board == StylePreviewBoard.Whiteboard ? BoardColors.Whiteboard : BoardColors.Blackboard;

    public void Dispose( )
    {
        if ( _disposed )
        {
            return;
        }

        _disposed = true;
        ReleaseChromeTarget( );
        _chromePreview?.Dispose( );
        _text.Dispose( );
    }
}

file static class PreviewNames
{
    internal const int BytesPerPixel = 4;
}
