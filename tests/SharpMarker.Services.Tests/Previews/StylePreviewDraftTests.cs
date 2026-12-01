using SharpMarker.Config;
using SharpMarker.Services.Previews;

namespace SharpMarker.Services.Tests;

/// <summary>Every drawing default the sample displays reaches the real raster, including text and arrow effects.</summary>
[Trait( "Category", "Linux" )]
public sealed class StylePreviewDraftTests
{
    [Theory]
    [InlineData( "highlighterOpacity" )]
    [InlineData( "fontFamily" )]
    [InlineData( "fontSize" )]
    [InlineData( "fontWeight" )]
    [InlineData( "fontItalic" )]
    [InlineData( "textHalo" )]
    [InlineData( "textHaloColor" )]
    [InlineData( "textBackground" )]
    [InlineData( "arrowHeadLength" )]
    [InlineData( "arrowHeadAngle" )]
    [InlineData( "arrowStyle" )]
    [InlineData( "arrowHeads" )]
    public void EachSampledDefaultChangesPixels( string key )
    {
        var drawing = new DrawingConfig { DefaultColor = "yellow" };
        var edited = Edited( key, drawing );
        using var renderer = new StylePreviewRenderer( );
        var text = new EnglishStylePreviewText( );
        var before = renderer.Render( new( ) { Drawing = drawing }, StylePreviewBoard.Blackboard, 400, 176, 1, text );
        var after = renderer.Render( new( ) { Drawing = edited }, StylePreviewBoard.Blackboard, 400, 176, 1, text );

        Assert.NotEqual( before.Pixels.Bgra.ToArray( ), after.Pixels.Bgra.ToArray( ) );
    }

    private static DrawingConfig Edited( string key, DrawingConfig drawing ) => key switch
    {
        "highlighterOpacity" => drawing with { HighlighterOpacity = 0.8f },
        "fontFamily" => drawing with { FontFamily = "Serif" },
        "fontSize" => drawing with { FontSize = 40 },
        "fontWeight" => drawing with { FontWeight = 900 },
        "fontItalic" => drawing with { FontItalic = true },
        "textHalo" => drawing with { TextHalo = false },
        "textHaloColor" => drawing with { TextHaloColor = TextHaloColor.Background },
        "textBackground" => drawing with { TextBackground = true },
        "arrowHeadLength" => drawing with { ArrowHeadLength = 48 },
        "arrowHeadAngle" => drawing with { ArrowHeadAngle = 45 },
        "arrowStyle" => drawing with { ArrowStyle = DefaultArrowStyle.Pointy },
        "arrowHeads" => drawing with { ArrowHeads = DefaultArrowHeads.Both },
        _ => drawing
    };
}
