using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// When the search finds nothing, the commands a query nearly names: every word matches by the search's rules or fuzzily, at least one
/// fuzzily, ranked by availability, literal words, words on the shown caption, fuzzy quality and catalogue order.
/// </summary>
public sealed class CloseMatchTests
{
    [Theory]
    [InlineData( "rectangel", CommandIds.ToolRectangle )]
    [InlineData( "recatngle", CommandIds.ToolRectangle )]
    [InlineData( "rct", CommandIds.ToolRectangle )]
    [InlineData( "rectangel tool", CommandIds.ToolRectangle )]
    [InlineData( "shpen", CommandIds.ToolShapePen )]
    [InlineData( "screnshot", CommandIds.ShareCaptureFullScreen )]
    [InlineData( "whitebaord", CommandIds.BackgroundToggleWhiteboard )]
    public void TheExamplesPutTheIntendedCommandFirst( string query, string id )
    {
        var catalog = Scenario.Start( ).App.Commands;

        Assert.Empty( catalog.Search( query ) );
        Assert.Equal( id, First( catalog, query ) );
    }

    [Fact]
    public void AChinesePaletteFindsATypoThroughTheEnglishLabel( )
    {
        var catalog = Scenario.Start( uiText: UiText.SimplifiedChinese ).App.Commands;

        var found = catalog.CloseMatches( "rectangel", null, _ => true, _ => true );

        Assert.Equal( CommandIds.ToolRectangle, found[0].Id.Value );
        Assert.Equal( "矩形工具", found[0].Label );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AToggleIsMatchedByItsCurrentCaptionInEitherLanguage( bool chinese )
    {
        var catalog = Scenario.Start( uiText: chinese ? UiText.SimplifiedChinese : UiText.English ).App.Commands;

        Assert.Contains( CommandIds.PresentToggleStatusBar, Ids( catalog, "hdie status bar", StatusBarShown ) );
        Assert.DoesNotContain( CommandIds.PresentToggleStatusBar, Ids( catalog, "hdie status bar", StatusBarHidden ) );
        Assert.Contains( CommandIds.PresentToggleStatusBar, Ids( catalog, "shwo status bar", StatusBarHidden ) );
    }

    [Fact]
    public void WithoutAStateReaderBothCaptionsOfAToggleCount( )
    {
        var catalog = Scenario.Start( ).App.Commands;

        Assert.Contains( CommandIds.PresentToggleStatusBar, Ids( catalog, "hdie status bar", null ) );
        Assert.Contains( CommandIds.PresentToggleStatusBar, Ids( catalog, "shwo status bar", null ) );
    }

    /// <summary>
    /// "hihglight" is one swap from "highlight", the whole first word of Highlight pointer, and one swap from the part of "highlighter"
    /// typed so far. Both are typos of equal quality, so the pointer, earlier in the catalogue, comes first.
    /// </summary>
    [Fact]
    public void ATypoOfHighlightFindsThePointerAndTheHighlighterTool( )
    {
        var found = Ids( Scenario.Start( ).App.Commands, "hihglight", null );

        Assert.Equal( CommandIds.PresentToggleHighlightPointer, found[0] );
        Assert.Contains( CommandIds.ToolHighlighter, found );
    }

    [Fact]
    public void ACommandThatCanRunComesBeforeOnesThatCannot( )
    {
        var catalog = Scenario.Start( ).App.Commands;
        var all = Ids( catalog, "rct", null );
        var last = all[^1];
        var blocked = catalog
            .CloseMatches( "rct", null, _ => true, command => command.Id.Value == last )
            .ToArray( )
            .Select( command => command.Id.Value )
            .ToArray( );

        Assert.Equal( CommandCatalog.CloseMatchLimit, all.Length );
        Assert.Equal( [last, .. all[..^1]], blocked );
    }

    [Fact]
    public void AnUnlistedCommandIsLeftOut( )
    {
        var catalog = Scenario.Start( ).App.Commands;
        var found = catalog
            .CloseMatches( "rectangel", null, command => command.Id.Value != CommandIds.ToolRectangle, _ => true )
            .ToArray( );

        Assert.NotEmpty( found );
        Assert.DoesNotContain( found, command => command.Id.Value == CommandIds.ToolRectangle );
    }

    [Fact]
    public void AMixedQueryNeedsEveryWordAndAtLeastOneFuzzyWord( )
    {
        var catalog = Scenario.Start( ).App.Commands;

        Assert.All( Ids( catalog, "rectangel tool", null ), id => Assert.Contains( "tool", catalog.Get( id ).Label, StringComparison.OrdinalIgnoreCase ) );
        Assert.Empty( Ids( catalog, "rectangel qqqqq", null ) );
        Assert.DoesNotContain( CommandIds.ToolRectangle, Ids( catalog, "rect", null ) );
    }

    [Theory]
    [InlineData( "" )]
    [InlineData( "   " )]
    [InlineData( "..." )]
    [InlineData( "?!" )]
    [InlineData( "#ff0001" )]
    [InlineData( "rectangel #1" )]
    [InlineData( "ctrl rectangel" )]
    [InlineData( "shift" )]
    [InlineData( "Control+V" )]
    [InlineData( "option+x" )]
    [InlineData( "矩形工" )]
    public void SomeQueriesHaveNoCloseMatches( string query )
    {
        Assert.Empty( Ids( Scenario.Start( ).App.Commands, query, null ) );
    }

    [Fact]
    public void AtMostFiveAreKept( )
    {
        var catalog = Scenario.Start( ).App.Commands;

        Assert.Equal( CommandCatalog.CloseMatchLimit, Ids( catalog, "tlbr", null ).Length );
    }

    [Theory]
    [InlineData( "available" )]
    [InlineData( "literal" )]
    [InlineData( "shown" )]
    [InlineData( "quality" )]
    [InlineData( "order" )]
    public void EachRankingKeyDecidesOnlyWhenTheKeysBeforeItTie( string key )
    {
        var worse = new CloseMatchRank( false, 1, 1, 100, 2 );
        var better = key switch
        {
            "available" => new CloseMatchRank( true, 0, 0, 0, 9 ),
            "literal" => worse with { Literal = 2, Shown = 0, Quality = 0, Order = 9 },
            "shown" => worse with { Shown = 2, Quality = 0, Order = 9 },
            "quality" => worse with { Quality = 101, Order = 9 },
            _ => worse with { Order = 1 }
        };

        Assert.True( better.Precedes( worse ) );
        Assert.False( worse.Precedes( better ) );
    }

    private static bool StatusBarShown( string command ) => command == CommandNames.ToggleStatusBar;

    private static bool StatusBarHidden( string command ) => false;

    private static string First( CommandCatalog catalog, string query ) => Ids( catalog, query, null )[0];

    private static string[] Ids( CommandCatalog catalog, string query, Func<string, bool>? isOn ) => catalog
        .CloseMatches( query, isOn, _ => true, _ => true )
        .ToArray( )
        .Select( command => command.Id.Value )
        .ToArray( );
}
