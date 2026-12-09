using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Rendering;
using SharpMarker.Services.Previews;
using SharpMarker.Services.Styles;

namespace SharpMarker.Services.Tests;

public sealed class StylePreviewPresetTests
{
    private static readonly EnglishStylePreviewText Text = new( );

    private static PresetSlot Slot( Tool tool ) => new( tool, new( new( 255, 64, 64 ), 6, null, 1, LineCap.Round, LineJoin.Round ),
        new( new AppConfig( ).Drawing.FontFamily, 20 ) );

    [Fact]
    public void EveryStorableToolHasItsOwnSampleOrAnExplicitPlaceholder( )
    {
        foreach ( var tool in Enum.GetValues<Tool>( ) )
        {
            var slot = Slot( tool );
            var library = StyleLibrary.BuiltIns with { Slots = PresetSlots.Empty.SetItem( 0, slot ) };
            Assert.Null( StyleLibraryStore.Problem( library ) );
            var shapes = StylePreviewScene.BuildPreset( slot, Text ).Shapes;
            var sample = shapes[^1];
            switch ( tool )
            {
                case Tool.Pen or Tool.ShapePen:
                    Assert.IsType<StrokeShape>( sample );
                    Assert.Equal( StrokeKind.Pen, (( StrokeShape ) sample).Kind );

                    break;
                case Tool.Highlighter:
                    Assert.Equal( StrokeKind.Highlighter, Assert.IsType<StrokeShape>( sample ).Kind );

                    break;
                case Tool.Redaction:
                    Assert.IsType<RedactionShape>( sample );
                    Assert.True( shapes.Length > 1 );

                    break;
                default:
                    AssertSample( tool, sample );

                    break;
            }
        }
    }

    private static void AssertSample( Tool tool, Shape sample )
    {
        var expected = tool switch
        {
            Tool.Arrow => typeof( ArrowShape ),
            Tool.Line => typeof( LineShape ),
            Tool.Rectangle => typeof( RectangleShape ),
            Tool.Ellipse => typeof( EllipseShape ),
            Tool.Text => typeof( TextShape ),
            Tool.Callout => typeof( CalloutShape ),
            Tool.Polygon => typeof( PolygonShape ),
            Tool.Stamp => typeof( StampShape ),
            _ => null
        };
        if ( expected is not null )
        {
            Assert.Equal( expected, sample.GetType( ) );

            return;
        }

        Assert.Equal( $"No preview for {ToolCaptions.Name( tool )}", Assert.IsType<TextShape>( sample ).Text );
    }

    [Fact]
    public void TheChineseTextSampleIncludesHanCharacters( )
    {
        var text = new SimplifiedChineseStylePreviewText( );

        var scene = StylePreviewScene.BuildPreset( Slot( Tool.Text ), text );

        Assert.Equal( "Aa 中文", Assert.IsType<TextShape>( Assert.Single( scene.Shapes ) ).Text );
    }

    [Theory]
    [InlineData( Tool.Select, "此工具无预览：选择" )]
    [InlineData( Tool.Eraser, "此工具无预览：橡皮擦" )]
    [InlineData( Tool.Laser, "此工具无预览：激光" )]
    [InlineData( Tool.Spotlight, "此工具无预览：聚光灯" )]
    [InlineData( Tool.ClickHighlights, "此工具无预览：点击高亮" )]
    [InlineData( Tool.Image, "此工具无预览：图像" )]
    public void UnsupportedToolsHaveChinesePlaceholderText( Tool tool, string expected )
    {
        var scene = StylePreviewScene.BuildPreset( Slot( tool ), new SimplifiedChineseStylePreviewText( ) );
        Assert.Equal( expected, Assert.IsType<TextShape>( Assert.Single( scene.Shapes ) ).Text );
    }

    [Theory]
    [InlineData( RedactionMode.BlackOut, RedactionAreaKind.Rectangle )]
    [InlineData( RedactionMode.Blur, RedactionAreaKind.Ellipse )]
    [InlineData( RedactionMode.Pixelate, RedactionAreaKind.Rectangle )]
    [InlineData( RedactionMode.Secure, RedactionAreaKind.Ellipse )]
    public void RedactionSampleKeepsSavedOptionsAboveItsInk( RedactionMode mode, RedactionAreaKind area )
    {
        var slot = Slot( Tool.Redaction ) with { Redaction = new( mode, area, 23 ) };
        var scene = StylePreviewScene.BuildPreset( slot, Text );
        var redaction = Assert.IsType<RedactionShape>( scene.Shapes[^1] );
        Assert.Equal( mode, redaction.Mode );
        Assert.Equal( area, redaction.Area.Kind );
        Assert.Equal( 23, redaction.Strength );
        Assert.Contains( scene.Shapes.RemoveAt( scene.Shapes.Length - 1 ), shape => shape is StrokeShape or TextShape );
    }

    [Fact]
    public void BlackOutHasAnOpaqueBlackInterior( )
    {
        using var renderer = new StylePreviewRenderer( );
        var slot = Slot( Tool.Redaction ) with { Redaction = new( RedactionMode.BlackOut ) };
        var pixels = renderer.RenderPreset( slot, 400, 176, 1, Text );
        var offset = (88 * pixels.Width + 180) * 4;
        Assert.Equal( new byte[] { 0, 0, 0, 255 }, pixels.Bgra.Slice( offset, 4 ).ToArray( ) );
    }

    [Theory]
    [InlineData( RedactionMode.Blur )]
    [InlineData( RedactionMode.Pixelate )]
    public void FilteringObscuresTheInkUnderTheRedaction( RedactionMode mode )
    {
        using var renderer = new StylePreviewRenderer( );
        var slot = Slot( Tool.Redaction ) with { Redaction = new( mode, Strength: 40 ) };
        var filtered = renderer.RenderPreset( slot, 400, 176, 1, Text );
        var weak = renderer.RenderPreset( slot with { Redaction = slot.Redaction with { Strength = 1 } }, 400, 176, 1, Text );
        Assert.NotEqual( weak.Bgra.ToArray( ), filtered.Bgra.ToArray( ) );

        var scene = StylePreviewScene.BuildPreset( slot, Text );
        var unredacted = scene with { Shapes = scene.Shapes.RemoveAt( scene.Shapes.Length - 1 ) };
        var raw = RenderSample( unredacted );
        var obscured = RenderSample( scene );
        var changed = 0;
        for ( var y = 60; y < 116; y++ )
        {
            for ( var x = 158; x < 242; x++ )
            {
                var offset = (y * raw.Width + x) * 4;
                var originalPixel = raw.Bgra.Span.Slice( offset, 4 );
                if ( !originalPixel.SequenceEqual( obscured.Bgra.Span.Slice( offset, 4 ) ) )
                {
                    changed++;
                }
            }
        }

        Assert.True( changed > 100 );
    }

    private static RasterPixels RenderSample( Scene scene ) => DocumentRaster.RenderPixels( scene, new( BoardColors.Whiteboard, null ),
        new Viewport( new( 400, 176 ) ), 400, 176, 1, _ => null, _ => null );

    [Theory]
    [InlineData( StrokeHalo.Off, false )]
    [InlineData( StrokeHalo.On, true )]
    public void BlackPenPresetUsesTheDraftHaloOnTheBlackboard( StrokeHalo halo, bool rim )
    {
        using var renderer = new StylePreviewRenderer( );
        var slot = Slot( Tool.Pen );
        slot = slot with { Style = slot.Style with { Stroke = new( 0, 0, 0 ) } };
        var pixels = renderer.RenderPreset( slot, 400, 176, 1, Text, new( ) { Drawing = new( ) { StrokeHalo = halo } } );
        var light = 0;
        for ( var y = 0; y < pixels.Height; y++ )
        {
            for ( var x = pixels.Width / 2; x < pixels.Width; x++ )
            {
                var offset = (y * pixels.Width + x) * 4;
                if ( pixels.Bgra.Span[offset] > 180 && pixels.Bgra.Span[offset + 1] > 180 && pixels.Bgra.Span[offset + 2] > 180 )
                {
                    light++;
                }
            }
        }

        Assert.Equal( rim, light > 30 );
    }

    [Fact]
    public void TextPresetUsesTheDraftTextHaloColour( )
    {
        using var renderer = new StylePreviewRenderer( );
        var slot = Slot( Tool.Text );
        slot = slot with { Text = slot.Text with { Halo = true }, Style = slot.Style with { Stroke = new( 255, 230, 70 ) } };
        var draft = new AppConfig { Drawing = new( ) { TextHaloColor = TextHaloColor.Ink } };
        var ink = renderer.RenderPreset( slot, 400, 176, 1, Text, draft );
        var background = renderer.RenderPreset( slot, 400, 176, 1, Text,
            draft with { Drawing = draft.Drawing with { TextHaloColor = TextHaloColor.Background } } );
        Assert.NotEqual( ink.Bgra.ToArray( ), background.Bgra.ToArray( ) );
    }
}
