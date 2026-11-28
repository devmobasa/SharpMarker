using System.Collections.Immutable;
using System.Runtime.InteropServices;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Rendering;

namespace SharpMarker.Services.Previews;

public enum ChromePreviewKind
{
    ClickHighlight,
    InputHud,
    Spotlight,
    StatusBar,
    ZoomPill
}

/// <summary>Localised sample input; key names remain the overlay's familiar chord spelling.</summary>
public sealed record ChromePreviewSample( string Undo, string Mouse, string Modifier, StylePreviewText Drawing, ChromePreviewText Text );

public sealed partial class StylePreviewRenderer
{
    private const float PreviewSpotlightRadius = 48;

    private const float SamplePadding = 8;

    private const int MaximumPreviewPixels = 4 * 1024 * 1024;

    private FrameComposer? _chromePreview;

    private bool _chromePreviewLight;

    /// <summary>Paints into reusable storage. Copy or consume the pixels before the next chrome render on this owner.</summary>
    public RasterPixels RenderChrome( AppConfig draft, ChromePreviewKind kind, int width, int height, double scale, double elapsedMs,
        ChromePreviewSample sample )
    {
        ObjectDisposedException.ThrowIf( _disposed, this );
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero( width );
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero( height );
        if ( !double.IsFinite( scale ) || scale <= 0 || width * scale * height * scale > MaximumPreviewPixels )
        {
            throw new ArgumentOutOfRangeException( nameof( scale ) );
        }

        var pixelScale = ( float ) scale;
        var pixelWidth = ( int ) MathF.Round( width * pixelScale, MidpointRounding.AwayFromZero );
        var pixelHeight = ( int ) MathF.Round( height * pixelScale, MidpointRounding.AwayFromZero );
        var target = ChromeTarget( pixelWidth, pixelHeight );
        _chromePreview ??= new FrameComposer( _text, lightChrome: ( ) => _chromePreviewLight );
        _chromePreviewLight = draft.Ui.LightChrome;
        var bounds = new Rect2( 0, 0, width, height );
        var nodes = CachedBackgroundNodes( draft, width, height, sample.Drawing );
        nodes = kind switch
        {
            ChromePreviewKind.ClickHighlight => nodes.Add( ClickNode( draft, bounds, elapsedMs ) ),
            ChromePreviewKind.Spotlight => nodes.Add( SpotlightNode( draft, bounds ) ),
            ChromePreviewKind.StatusBar or ChromePreviewKind.ZoomPill => nodes.AddRange( PillNodes( draft, kind, width, height, sample.Text ) ),
            _ => nodes.AddRange( HudNodes( draft.InputHud, bounds, sample ) )
        };

        _chromePreview.Render( target, nodes, new Viewport( new( width, height ) ), ( float ) scale, forceFull: true );
        Marshal.Copy( target.GetPixels( ), _chromePixels, 0, _chromePixels.Length );

        return new( target.Width, target.Height, _chromePixels );
    }

    private static ImmutableArray<DisplayNode> BackgroundNodes( AppConfig draft, int width, int height, StylePreviewText text )
    {
        var scene = StylePreviewScene.Build( draft, text );
        var shapes = scene.Shapes.Select( shape => new DisplayNode( new( NodeLayer.Document, LocalNames.Sample, 0, shape.Id ),
            default, NodeSpace.World, shape ) ).ToImmutableArray( );

        return
        [
            new( new( NodeLayer.Background, LocalNames.Sample, 0 ), new( 0, 0, width, height ), NodeSpace.Screen,
                new Backdrop( BoardColors.Whiteboard, null ) ),
            new( new( NodeLayer.Document, LocalNames.Sample, 0 ), default, NodeSpace.World, new DocumentVisual( shapes, null ) )
        ];
    }

    private DisplayNode ClickNode( AppConfig draft, Rect2 bounds, double elapsedMs )
    {
        var visual = PresentationGeometry.ClickRing( draft.ClickHighlight, bounds.Center, elapsedMs, _chromePen );

        return new( new( NodeLayer.Presentation, LocalNames.Click, 0 ), bounds, NodeSpace.Screen, visual );
    }

    private static DisplayNode SpotlightNode( AppConfig draft, Rect2 bounds )
    {
        var overlay = draft.Overlay;
        var visual = new PresentationVisual( PresentationKind.Spotlight, bounds.Center, PreviewSpotlightRadius, overlay.SpotlightDimOpacity )
        {
            Feather = overlay.SpotlightFeather,
            Magnification = overlay.SpotlightMagnification
        };

        return new( new( NodeLayer.Presentation, LocalNames.Spotlight, 0 ), bounds, NodeSpace.Screen, visual );
    }

    private IEnumerable<DisplayNode> HudNodes( InputHudConfig hud, Rect2 bounds, ChromePreviewSample sample )
    {
        var captions = new List<string>( );
        captions.Add( hud.CombineRepeats ? sample.Undo + " ×3" : sample.Undo );
        if ( !hud.CombineRepeats )
        {
            captions.Add( sample.Undo );
            captions.Add( sample.Undo );
        }

        if ( hud.ShowBareModifiers )
        {
            captions.Add( sample.Modifier );
        }

        if ( hud.ShowMouse )
        {
            captions.Add( sample.Mouse );
        }

        var left = SamplePadding;
        var index = 0;
        foreach ( var caption in captions.TakeLast( hud.MaxEntries ) )
        {
            var measured = _text.Layout( caption, new( LocalNames.SampleFont, hud.FontSize ), null );
            var width = PresentationGeometry.HudChipWidth( measured.Size.Width );
            var height = PresentationGeometry.HudChipHeight( hud.FontSize );
            var rect = new Rect2( left, bounds.Center.Y - height / 2, left + width, bounds.Center.Y + height / 2 );
            left += width + SamplePadding;

            yield return new( new( NodeLayer.Chrome, LocalNames.Hud, index++ ), rect, NodeSpace.Screen,
                new ChipVisual( caption, 1 ) { FontSize = hud.FontSize } );
        }
    }
}

file static class LocalNames
{
    internal const string SampleFont = "Sans";

    internal const string Sample = "settings-preview";

    internal const string Click = "Click";

    internal const string Spotlight = "spotlight";

    internal const string Hud = "input-hud";
}
