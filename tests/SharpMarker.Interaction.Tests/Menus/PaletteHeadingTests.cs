using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>The palette's headings: the group scrolled into stays named at the top, and a heading never ends the rows shown.</summary>
public sealed class PaletteHeadingTests
{
    private const int PressesPastTheLastRow = 400;

    [Fact]
    public void EveryScrollPositionStartsWithAHeadingAndEndsWithARow( )
    {
        var s = Scenario.Start( ).Command( CommandNames.OpenCommandPalette );
        for ( var step = 0; step < PressesPastTheLastRow; step++ )
        {
            var rows = Rows( s );

            Assert.Equal( WidgetKinds.SectionHeader, rows[0].Kind );
            Assert.NotEqual( WidgetKinds.SectionHeader, rows[^1].Kind );
            Assert.Single( rows, row => row.Focused );

            s.Key( TestKeys.Down );
        }
    }

    [Fact]
    public void ScrollingBackUpShowsTheFirstRowOfEachGroup( )
    {
        var s = Scenario.Start( ).Command( CommandNames.OpenCommandPalette );
        var first = Rows( s )[1].Label;

        s.Key( TestKeys.End ).Key( TestKeys.Home );

        var rows = Rows( s );
        Assert.Equal( first, rows[1].Label );
        Assert.True( rows[1].Focused );
    }

    [Fact]
    public void PagesNameTheirBoardFirst( )
    {
        var s = Scenario.StartCanvas( );
        var board = s.Session.Document.ActiveBoard.Name;
        var page = s.Scene.Name;
        s.Command( CommandNames.NextBoard ).Command( CommandNames.OpenCommandPalette );

        var rows = Rows( s );

        Assert.Equal( "Recent pages", rows[0].Label );
        Assert.Equal( $"{board} › {page}", rows[1].Label );
        Assert.Null( rows[1].Detail );
    }

    private static WidgetVisual[] Rows( Scenario s ) => s.App.Build( )
        .Where( node => node.Key.Owner == TestNodeNames.PaletteRow )
        .Select( node => ( WidgetVisual ) node.Payload )
        .ToArray( );
}
