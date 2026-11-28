using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// A close match's row marks what the query nearly matched on the label it paints: a word with a literal match keeps today's marks, a
/// typo marks the word it names and a subsequence its letters. A label matched only through a hidden caption stays plain.
/// </summary>
public sealed class PaletteCloseMatchEmphasisTests
{
    /// <summary>Woman technologist: a woman, a zero-width joiner and a laptop, painted as one grapheme.</summary>
    private const string Technologist = "\U0001F469\u200D\U0001F4BB";

    private const string Woman = "\U0001F469";

    [Theory]
    [InlineData( "Rectangle tool", "rct", "[R]e[ct]angle tool" )]
    [InlineData( "Shape Pen tool", "shpen", "[Sh]ape [Pen] tool" )]
    public void ASubsequenceMarksItsLetters( string label, string query, string expected )
    {
        Assert.Equal( expected, Marked( CommandCatalog.Emphasis( label, query, close: true ) ) );
    }

    [Theory]
    [InlineData( "Rectangle tool", "rectangel", "[Rectangle] tool" )]
    [InlineData( "Rectangle tool", "rectag", "[Rectangle] tool" )]
    [InlineData( "Turn on highlight pointer", "hihglight", "Turn on [highlight] pointer" )]
    [InlineData( "Interface theme ›", "intrface theme", "[Interface] [theme] ›" )]
    [InlineData( "Rectangle tool", "rectangel tool", "[Rectangle] [tool]" )]
    public void ATypoMarksTheWordItNamesAndALiteralWordKeepsItsMarks( string label, string query, string expected )
    {
        Assert.Equal( expected, Marked( CommandCatalog.Emphasis( label, query, close: true ) ) );
    }

    [Theory]
    [InlineData( "矩形", "rectangel" )]
    [InlineData( "形状笔工具", "shpen" )]
    public void ALabelMatchedOnlyThroughAHiddenCaptionIsPlain( string label, string query )
    {
        Assert.Empty( CommandCatalog.Emphasis( label, query, close: true ) );
    }

    [Fact]
    public void ACombiningMarkStaysWithItsLetter( )
    {
        Assert.Equal( "[C]a[fé] tool", Marked( CommandCatalog.Emphasis( "Café tool", "cfe", close: true ) ) );
    }

    [Fact]
    public void ALiteralMarkOnACloseRowCoversWholeGraphemes( )
    {
        var runs = CommandCatalog.Emphasis( $"{Technologist} Rectangle tool", $"{Woman} rectangel", close: true );

        Assert.Equal( $"[{Technologist}] [Rectangle] tool", Marked( runs ) );
    }

    /// <summary>The palette knows a close match by its heading, so no result group may be captioned the same.</summary>
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void NoResultGroupSharesTheCloseMatchesHeading( bool chinese )
    {
        var text = chinese ? UiText.SimplifiedChinese : UiText.English;
        var groups = Enum
            .GetValues<PaletteKind>( )
            .Select( kind => text.CommandPanel.ResultGroups[kind] );

        Assert.DoesNotContain( text.CommandPanel.CloseMatches, groups );
    }

    [Theory]
    [InlineData( "Rectangle tool", "rectangel" )]
    [InlineData( "Rectangle tool", "rct" )]
    [InlineData( "Shape Pen tool", "shpen" )]
    public void ARowTodaysRulesFoundGetsNoFuzzyMarks( string label, string query )
    {
        Assert.Empty( CommandCatalog.Emphasis( label, query ) );
    }

    [Fact]
    public void ThePaletteMarksItsCloseMatchesAndHoverKeepsTheSamePieces( )
    {
        var s = Scenario
            .Start( size: new( 1280, 800 ) )
            .Command( CommandNames.OpenCommandPalette )
            .Text( "rectangel" );

        var row = Row( s, "Rectangle tool" );
        Assert.Equal( "[Rectangle] tool", Marked( row.Visual.Emphasis ) );

        s.Move( row.Bounds.Center.X, row.Bounds.Center.Y );

        var hovered = Row( s, "Rectangle tool" );
        Assert.True( hovered.Visual.Hovered );
        Assert.True( row.Visual.Emphasis == hovered.Visual.Emphasis, "hovering built new pieces" );
    }

    [Fact]
    public void AChinesePaletteShowsItsCloseMatchesPlain( )
    {
        var s = Scenario
            .Start( size: new( 1280, 800 ), uiText: UiText.SimplifiedChinese )
            .Command( CommandNames.OpenCommandPalette )
            .Text( "rectangel" );

        Assert.Empty( Row( s, "矩形工具" ).Visual.Emphasis );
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
