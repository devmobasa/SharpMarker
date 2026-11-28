using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Palette rows emphasise the parts of their label the query matched, by the palette search's own label rules.</summary>
public sealed class PaletteEmphasisTests
{
    [Theory]
    [InlineData( "Pen tool", "pe", "[Pe]n tool" )]
    [InlineData( "Hide status bar", "sta", "Hide [sta]tus bar" )]
    [InlineData( "Hide status bar", "status bar", "Hide [status] [bar]" )]
    [InlineData( "Highlighter tool", "ight", "Highl[ight]er tool" )]
    [InlineData( "Floating board/page badge", "page", "Floating board/[page] badge" )]
    [InlineData( "Undo all, step by step", "step", "Undo all, [step] by [step]" )]
    [InlineData( "画笔工具", "工具", "画笔[工具]" )]
    [InlineData( "画笔工具", "pen 画", "[画]笔工具" )]
    [InlineData( "隐藏状态栏", "状态", "隐藏[状态]栏" )]
    public void TheMatchedPartsOfTheLabelAreEmphasised( string label, string query, string expected )
    {
        Assert.Equal( expected, Marked( CommandCatalog.Emphasis( label, query ) ) );
    }

    [Theory]
    [InlineData( "Show status bar", "s" )]
    [InlineData( "Status bar", "" )]
    [InlineData( "Status bar", "toggle" )]
    [InlineData( "Status bar", "present" )]
    [InlineData( "Undo", "ctrl z" )]
    [InlineData( "画笔工具", "pen" )]
    public void ARowFoundOnlyByItsCategoryKeywordsLanguageOrKeysIsPlain( string label, string query )
    {
        Assert.Empty( CommandCatalog.Emphasis( label, query ) );
    }

    [Fact]
    public void PaletteRowsCarryTheirEmphasisAndHoverKeepsTheSamePieces( )
    {
        var s = Scenario
            .Start( size: new( 1280, 800 ) )
            .Command( CommandNames.OpenCommandPalette )
            .Text( "status" );

        var row = Row( s, "Hide status bar" );
        Assert.Equal( "Hide [status] bar", Marked( row.Visual.Emphasis ) );

        s.Move( row.Bounds.Center.X, row.Bounds.Center.Y );

        var hovered = Row( s, "Hide status bar" );
        Assert.True( hovered.Visual.Hovered );
        Assert.True( row.Visual.Emphasis == hovered.Visual.Emphasis, "hovering built new pieces" );
    }

    [Fact]
    public void ARowFoundByAnAliasIsPlainWhileItsNeighboursAreEmphasised( )
    {
        var s = Scenario
            .Start( size: new( 1280, 800 ) )
            .Command( CommandNames.ToggleStatusBar )
            .Command( CommandNames.OpenCommandPalette )
            .Text( "hide" );

        Assert.Equal( "[Hide] toolbar", Marked( Row( s, "Hide toolbar" ).Visual.Emphasis ) );
        Assert.Empty( Row( s, "Show status bar" ).Visual.Emphasis );
    }

    [Fact]
    public void ChineseRowsEmphasiseMidPhraseMatches( )
    {
        var s = Scenario
            .Start( size: new( 1280, 800 ), uiText: UiText.SimplifiedChinese )
            .Command( CommandNames.OpenCommandPalette )
            .Text( "笔工具" );

        Assert.Equal( "画[笔工具]", Marked( Row( s, "画笔工具" ).Visual.Emphasis ) );
    }

    private static (WidgetVisual Visual, Rect2 Bounds) Row( Scenario s, string label )
    {
        var node = s
            .App.Build( )
            .First( node => node.Key.Owner == TestNodeNames.PaletteRow && node.Payload is WidgetVisual widget && widget.Label == label );

        return (( WidgetVisual ) node.Payload, node.Bounds);
    }

    private static string Marked( IEnumerable<LabelRun> runs ) => string.Concat( runs.Select( run => run.Emphasised ? "[" + run.Text + "]" : run.Text ) );
}
