using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Sessions;
using SharpMarker.Rendering;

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
        var ground = Color( board );
        var halo = draft.Drawing.StrokeHalo;

        var pixels = RenderScene( StylePreviewScene.Build( draft, text ), ground, width, height, scale, Colors( draft.Drawing ) );
        var hardToSee = ReadableInk.IsHardToSee( tools.StyleFor( Tool.Pen ).Stroke, ground, null, tools, halo );

        var description = text.Describe( text.Board( board ), draft.Drawing.DefaultColor, draft.Drawing.DefaultThickness, halo );

        return new( pixels, hardToSee, description );
    }

    /// <summary>A single sample crosses both plain boards. Neither a rename nor a palette edit changes these pixels.</summary>
    public RasterPixels RenderPreset( PresetSlot slot, int width, int height, double scale, StylePreviewText text, AppConfig? draft = null )
    {
        ObjectDisposedException.ThrowIf( _disposed, this );

        var scene = StylePreviewScene.BuildPreset( slot, text );
        var viewport = PresetViewport( scene, width, height );
        var colors = Colors( draft?.Drawing ?? new DrawingConfig( ) );
        var light = RenderView( scene, BoardColors.Whiteboard, viewport, width, height, scale, colors );
        var dark = RenderView( scene, BoardColors.Blackboard, viewport, width, height, scale, colors );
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

    private Viewport PresetViewport( Scene scene, int width, int height )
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
