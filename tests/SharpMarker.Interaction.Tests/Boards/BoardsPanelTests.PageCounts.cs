using SharpMarker.Config;
using SharpMarker.Interaction.Localization;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class BoardsPanelTests
{
    /// <summary>
    /// A board has no pages until it is first opened. Its row says so in the board peek's words, "No pages yet", rather than counting
    /// zero pages, which read as if its pages were lost.
    /// </summary>
    [Fact]
    public void ABoardNotYetOpenedSaysItHasNoPagesYet( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleSceneList );

        Assert.Equal( "No pages yet", BoardDetail( s, "Blackboard" ) );
        Assert.Equal( "1 page", BoardDetail( s, "Transparent" ) );
    }

    [Theory]
    [InlineData( false, 0, false, "No pages yet" )]
    [InlineData( false, 0, true, "Pinned · No pages yet" )]
    [InlineData( false, 1, true, "Pinned · 1 page" )]
    [InlineData( false, 2, false, "2 pages" )]
    [InlineData( true, 0, false, "暂无页面" )]
    [InlineData( true, 0, true, "已固定 · 暂无页面" )]
    [InlineData( true, 2, false, "2 页" )]
    public void EachLanguageNamesABoardWithoutPagesAndCountsTheRest( bool chinese, int count, bool pinned, string expected )
    {
        var text = chinese ? UiText.SimplifiedChinese : UiText.English;

        Assert.Equal( expected, text.Boards.PageCount( count, pinned ) );
    }

    private static string? BoardDetail( Scenario s, string board ) => s
        .App.Build( )
        .Where( node => node.Key.Owner == TestNodeNames.BoardsBoard )
        .Select( node => node.Payload )
        .OfType<WidgetVisual>( )
        .Single( visual => visual.Label == board ).Detail;
}
