using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class PaletteDiscoverabilityTests
{
    [Fact]
    public void LogFolderIsOfferedWhenTheHostSuppliesItsPath( )
    {
        const string label = "Open log folder";
        var s = Scenario.Start( );
        s.Command( CommandNames.OpenCommandPalette ).Text( label );
        Assert.DoesNotContain( Rows( s ), row => row.Label == label );

        var folder = Path.Combine( "profile", "logs" );
        s = Scenario.Start( );
        s.App.ConfigureLogFolder( folder );
        s.Command( CommandNames.OpenCommandPalette ).Text( label );
        Assert.Contains( Rows( s ), row => row.Label == label && row.Focused );
        s.Key( TestKeys.Enter );

        var link = Assert.Single( s.Effects.OfType<LaunchTrayLink>( ) );
        Assert.Equal( CommandNames.OpenLogFolder, link.Link );
        Assert.Equal( folder, link.Target );
    }

    [Fact]
    public void EmptyQueryGroupsSuggestionsBeforeTheCatalogueAndHeadingsNeverTakeFocus( )
    {
        var s = Scenario.Start( ).Command( CommandNames.OpenCommandPalette );
        var rows = Rows( s );
        Assert.Equal( WidgetKinds.SectionHeader, rows[0].Kind );
        Assert.Equal( "SUGGESTED", rows[0].Label );
        Assert.Contains( rows, row => row.Kind == WidgetKinds.SectionHeader && row.Label == "ALL COMMANDS" );
        Assert.Equal( rows.Where( row => row.Kind == WidgetKinds.Command ).Select( row => row.Label ).Distinct( ),
            rows.Where( row => row.Kind == WidgetKinds.Command ).Select( row => row.Label ) );
        Assert.DoesNotContain( rows, row => row.Kind == WidgetKinds.SectionHeader && row.Focused );
        s.Key( TestKeys.Down );
        Assert.DoesNotContain( Rows( s ), row => row.Kind == WidgetKinds.SectionHeader && row.Focused );
    }

    [Fact]
    public void FooterFollowsTheHighlightedRowAndKeepsItsRefusalReason( )
    {
        var s = Scenario.Start( ).Command( CommandNames.OpenCommandPalette ).Text( "Pen tool" );
        Assert.Equal( "Run Enter · Rebind Ctrl+E", Hint( s ) );

        s.Key( "Ctrl+U" ).Text( "Back to last page" );

        Assert.Equal( "No page to go back to · Rebind Ctrl+E", Hint( s ) );
    }

    private static string Hint( Scenario s ) =>
        (( WidgetVisual ) s.App.Build( ).Single( node => node.Key.Owner == "palette:hint" ).Payload).Label;

    private static WidgetVisual[] Rows( Scenario s ) => s.App.Build( )
        .Where( node => node.Key.Owner == TestNodeNames.PaletteRow )
        .Select( node => ( WidgetVisual ) node.Payload )
        .ToArray( );
}
