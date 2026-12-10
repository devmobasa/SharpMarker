using System.Collections.Immutable;
using System.Runtime.InteropServices;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Rendering;
using SkiaSharp;

namespace SharpMarker.Services.Previews;

public sealed partial class StylePreviewRenderer
{
    private const string ChromePreviewOwner = "preview:chrome";

    private const float ChromeInset = 8;

    private const float ChromeButtonSize = 32;

    private const int ChromeButtons = 3;

    private static readonly string[] ChromeIcons = [CommandIds.ToolPen, CommandIds.ToolRectangle, CommandIds.ToolSelect];

    /// <summary>A small toolbar drawn by the overlay composer, never re-created in Avalonia.</summary>
    public RasterPixels RenderChrome( UiConfig ui, int width, int height, double scale )
    {
        var nodes = ChromePanel( width, height );
        for ( var item = 0; item < ChromeButtons; item++ )
        {
            var left = ChromeInset + item * (ChromeButtonSize + ChromeInset);
            var bounds = new Rect2( left, ChromeInset, left + ChromeButtonSize, ChromeInset + ChromeButtonSize );
            nodes.Add( new( new( NodeLayer.Chrome, ChromePreviewOwner, item + 1 ), bounds, NodeSpace.Screen,
                new WidgetVisual( WidgetKinds.Button, "", Pressed: item == 1 ) { Checked = item == 0, IconKey = ChromeIcons[item] } ) );
        }

        return RenderChromeNodes( ui, width, height, scale, nodes.ToImmutable( ) );
    }

    private static ImmutableArray<DisplayNode>.Builder ChromePanel( int width, int height )
    {
        var nodes = ImmutableArray.CreateBuilder<DisplayNode>( );
        nodes.Add( new( new( NodeLayer.Chrome, ChromePreviewOwner, 0 ), new( 0, 0, width, height ), NodeSpace.Screen,
            new WidgetVisual( WidgetKinds.Panel, "" ) ) );

        return nodes;
    }

    private RasterPixels RenderChromeNodes( UiConfig ui, int width, int height, double scale, ImmutableArray<DisplayNode> nodes )
    {
        ObjectDisposedException.ThrowIf( _disposed, this );

        var accentText = ui.Accent == UiAccentNames.Desktop ? ui.DesktopAccent : ui.Accent;
        Rgba? accent = Rgba.TryParseHex( accentText, out var parsed ) ? parsed : null;
        var viewport = new Viewport( new( width, height ) );
        var pixelScale = ( float ) scale;
        var size = TargetPixelSize.For( viewport.Size, pixelScale );

        using var composer = new FrameComposer( _text, lightChrome: ( ) => ui.LightChrome, chromeAccent: ( ) => accent );
        using var bitmap = new SKBitmap( size.Width, size.Height, SKColorType.Bgra8888, SKAlphaType.Premul );
        composer.Render( bitmap, nodes, viewport, pixelScale );
        var bytes = new byte[bitmap.ByteCount];
        Marshal.Copy( bitmap.GetPixels( ), bytes, 0, bytes.Length );

        return new( bitmap.Width, bitmap.Height, bytes );
    }

    /// <summary>The drawing inputs read by the profile's sample scene and its stroke halo.</summary>
    public static object ProfileSceneKey( DrawingConfig drawing )
    {
        var thickness = Math.Clamp( drawing.DefaultThickness, drawing.MinThickness, drawing.MaxThickness );
        var ink = (drawing.DefaultColor, thickness, drawing.SmoothingPasses, drawing.StrokeHalo, drawing.HighlighterOpacity);
        var arrow = (drawing.ArrowStyle, drawing.ArrowHeads, drawing.ArrowHeadLength, drawing.ArrowHeadAngle);
        var font = (drawing.FontFamily, drawing.FontSize, drawing.FontWeight, drawing.FontItalic);

        return (ink, arrow, font, drawing.TextHalo, drawing.TextBackground);
    }

    public RasterPixels RenderProfile( string id, AppConfig draft, int width, int height, double scale, StylePreviewText text )
    {
        ObjectDisposedException.ThrowIf( _disposed, this );

        var custom = draft.RenderProfiles.Profiles.FirstOrDefault( profile => profile.Id == id );
        var colors = InkColors.For( RenderProfileNames.BuiltIn( id ), draft.Drawing.StrokeHalo );
        if ( custom is not null )
        {
            colors = InkColors.Custom( new RenderColorProfile( custom ), draft.Drawing.StrokeHalo, true, false );
        }

        return RenderScene( StylePreviewScene.Build( draft, text ), BoardColors.Whiteboard, width, height, scale, colors );
    }

    /// <summary>Exact palette mappings for a duplicate, including Print's computed output rather than a new stored profile kind.</summary>
    public static ImmutableArray<RenderColorMapping> ProfileMappings( string id, IEnumerable<string> palette )
    {
        var colors = InkColors.For( RenderProfileNames.BuiltIn( id ), StrokeHalo.Off );

        return [.. palette.Select( hex => ProfileMapping( colors, hex ) )];
    }

    private static RenderColorMapping ProfileMapping( InkColors colors, string hex )
    {
        var shown = colors.Ink( ParsePreviewColor( hex ), new( BoardColors.Whiteboard, null ) );

        return new( ) { From = hex, To = shown.ToHex( ) };
    }

    private static Rgba ParsePreviewColor( string hex )
    {
        if ( !Rgba.TryParseHex( hex, out var color ) )
        {
            throw new ArgumentException( "A preview colour must be hexadecimal.", nameof( hex ) );
        }

        return color;
    }
}
