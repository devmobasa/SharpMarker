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
    public void ResetFooterNamesAnOriginallyUnboundCommand( )
    {
        var command = CommandSpecifications.All.Single( item => item.Name == CommandNames.OpenSessionPanel );
        var config = new AppConfig { Keybindings = new AppConfig( ).Keybindings.SetItem( command.Id, ["Ctrl+9"] ) };
        var s = Scenario.Start( config: config ).Command( CommandNames.OpenCommandPalette ).Text( "Manage sessions" );
        var hint = ( WidgetVisual ) s.App.Build( ).Single( node => node.Key.Owner == "palette:hint" ).Payload;
        Assert.Contains( "Ctrl+R reset to Not bound", hint.Label, StringComparison.Ordinal );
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

    [Theory]
    [InlineData( false, true, false )]
    [InlineData( true, false, true )]
    public void FooterOnlyOffersActionsThatApplyToTheFocusedCommand( bool unbound, bool delete, bool reset )
    {
        var config = new AppConfig( );
        if ( unbound )
        {
            config = config with { Keybindings = config.Keybindings.SetItem( new( CommandIds.ToolPen ), [] ) };
        }

        var s = Scenario.Start( config: config ).Command( CommandNames.OpenCommandPalette ).Text( "Pen tool" );
        var hint = ( WidgetVisual ) s.App.Build( ).Single( node => node.Key.Owner == "palette:hint" ).Payload;
        Assert.Contains( "Ctrl+E", hint.Label, StringComparison.Ordinal );
        Assert.Equal( delete, hint.Label.Contains( "Ctrl+Delete", StringComparison.Ordinal ) );
        Assert.Equal( reset, hint.Label.Contains( "Ctrl+R reset to F", StringComparison.Ordinal ) );
    }

    private static WidgetVisual[] Rows( Scenario s ) => s.App.Build( )
        .Where( node => node.Key.Owner == TestNodeNames.PaletteRow )
        .Select( node => ( WidgetVisual ) node.Payload )
        .ToArray( );
}
