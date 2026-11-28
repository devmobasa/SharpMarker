using System.Collections.Immutable;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>The search index and its matching rules, with no window.</summary>
public sealed class SettingsSearchTests
{
    private static readonly AppConfig Defaults = new( );

    private static SearchResult Single( string query, SearchKind kind ) =>
        Assert.Single( SettingsSearch
            .Find( Defaults, query, ConfiguratorText.English )
            .SelectMany( group => group.Results ), result => result.Kind == kind );

    [Fact]
    public void AQueryIsSplitIntoDistinctLowerCaseWords( )
    {
        Assert.Equal( ["pen", "width"], SettingsSearch.Words( "  Pen   WIDTH pen " ) );
        Assert.Empty( SettingsSearch.Words( "   " ) );
        Assert.Empty( SettingsSearch.Find( Defaults, "  ", text: ConfiguratorText.English ) );
    }

    [Fact]
    public void EveryWordMustAppearInTheItemsTextIgnoringCase( )
    {
        var words = SettingsSearch.Words( "STROKE width" );

        Assert.True( SettingsSearch.Matches( "Starting stroke width, within the limits", words ) );
        Assert.False( SettingsSearch.Matches( "Starting stroke colour", words ) );
    }

    [Fact]
    public void ASettingIsFoundByItsLabelItsDescriptionAndItsJsonKey( )
    {
        foreach ( var query in new[] { "default thickness", "starting stroke", "defaultThickness", "DEFAULTTHICKNESS" } )
        {
            var found = Assert.Single( SettingsSearch
                .Find( Defaults, query, ConfiguratorText.English )
                .SelectMany( group => group.Results ), result => result.Key == "defaultThickness" );

            Assert.Equal( ("drawing", SearchKind.Setting, "Default thickness"), (found.Section, found.Kind, found.Label) );
        }
    }

    [Theory]
    [InlineData( "size" )]
    [InlineData( "dimensions" )]
    [InlineData( "measure" )]
    [InlineData( "readout" )]
    [InlineData( "width" )]
    [InlineData( "height" )]
    [InlineData( "width height" )]
    [InlineData( "showShapeSize" )]
    public void TheShapeSizeToggleIsFoundByItsSearchTerms( string query )
    {
        var found = Assert.Single( SettingsSearch
            .Find( Defaults, query, ConfiguratorText.English )
            .SelectMany( group => group.Results ), result => result.Key == "showShapeSize" );

        Assert.Equal( ("drawing", SearchKind.Setting, "Show size while drawing shapes"), (found.Section, found.Kind, found.Label) );
    }

    [Fact]
    public void ASectionIsFoundByItsTitleAndItsDescription( )
    {
        var byTitle = Single( "pdf export", SearchKind.Section );
        var byDescription = Single( "optional labels", SearchKind.Section );

        Assert.Equal( "pdf", byTitle.Section );
        Assert.Equal( "pdf", byDescription.Section );
        Assert.Equal( "PDF export", byTitle.Label );
    }

    [Fact]
    public void TheBoardsPageSettingsAndTemplateNamesAreIndexed( )
    {
        var config = Defaults with { Boards = Defaults.Boards with { Templates = [new( ) { Id = "kanban", Name = "Team Kanban" }] } };

        var start = Assert.Single( SettingsSearch
            .Find( config, "start board", ConfiguratorText.English )
            .Where( group => group.Section == "boards" )
            .SelectMany( group => group.Results ), result => result.Kind == SearchKind.Setting && result.Key == BoardKeys.Start );

        var template = Assert.Single( SettingsSearch
            .Find( config, "kanban", ConfiguratorText.English )
            .SelectMany( group => group.Results ) );

        Assert.Equal( ("boards", "start"), (start.Section, start.Key) );
        Assert.Equal( (SearchKind.Template, "boards", "kanban", "Team Kanban"), (template.Kind, template.Section, template.Key, template.Label) );
        Assert.Contains( SettingsSearch.Find( config, "team", text: ConfiguratorText.English ), group => group.Section == "boards" );
        Assert.Empty( SettingsSearch.Find( Defaults, "kanban", text: ConfiguratorText.English ) );
    }

    [Fact]
    public void ACommandIsFoundByLabelCategoryIdAndCurrentAndDefaultChords( )
    {
        var pen = CommandSpecifications.All.Single( command => command.Id.Value == CommandIds.ToolPen );
        var config = Defaults with { Keybindings = Defaults.Keybindings.Add( pen.Id, ["Ctrl+Alt+J"] ) };

        foreach ( var query in new[] { pen.Label, pen.Category, CommandIds.ToolPen, "ctrl+alt+j", pen.DefaultBindings[0] } )
        {
            Assert.Contains( SettingsSearch
                .Find( config, query, ConfiguratorText.English )
                .SelectMany( group => group.Results ), result => result is { Kind: SearchKind.Command, Key: CommandIds.ToolPen } );
        }

        var found = SettingsSearch
            .Find( config, CommandIds.ToolPen, ConfiguratorText.English )
            .SelectMany( group => group.Results )
            .Single( result => result.Kind == SearchKind.Command );

        Assert.Equal( "keybindings", found.Section );
        Assert.Contains( "Ctrl+Alt+J", found.Description, StringComparison.Ordinal );
        Assert.Contains( "default " + pen.DefaultBindings[0], found.Description, StringComparison.Ordinal );
    }

    [Fact]
    public void AnUnboundCommandSaysSo( )
    {
        var pen = CommandSpecifications.All.Single( command => command.Id.Value == CommandIds.ToolPen );
        var config = Defaults with { Keybindings = Defaults.Keybindings.Add( pen.Id, [] ) };

        var found = Assert.Single( SettingsSearch
            .Find( config, CommandIds.ToolPen, ConfiguratorText.English )
            .SelectMany( group => group.Results ), result => result.Kind == SearchKind.Command );

        Assert.Contains( "unbound", found.Description, StringComparison.Ordinal );
    }

    [Fact]
    public void ResultsAreGroupedInSidebarOrderWithTheSectionFirst( )
    {
        var groups = SettingsSearch.Find( Defaults, "color", text: ConfiguratorText.English );
        var order = SettingsSections.Flatten( SettingsSections.Arrange( SettingsSections.Available( ) ) );

        Assert.True( groups.Length > 1 );
        Assert.Equal( groups.Select( group => group.Section ), groups
            .Select( group => group.Section )
            .OrderBy( section => order.IndexOf( section ) ) );

        Assert.All( groups, group => Assert.Equal( SettingsCatalog.Title( group.Section, text: ConfiguratorText.English ), group.Title ) );
        var overlay = SettingsSearch.Find( Defaults, "overlay", text: ConfiguratorText.English )[0];
        Assert.Equal( (SearchKind.Section, "Overlay"), (overlay.Results[0].Kind, overlay.Results[0].Label) );
    }

    [Fact]
    public void WordsMatchOnlyAtTheStartOfAWord( )
    {
        var pen = SettingsSearch.Words( "pen" );

        Assert.True( SettingsSearch.Matches( "Pen tool", pen ) );
        Assert.True( SettingsSearch.Matches( "Controls dodge the pen", pen ) );
        Assert.False( SettingsSearch.Matches( "Background when the overlay opens.", pen ) );
        Assert.True( SettingsSearch.Matches( "defaultThickness", SettingsSearch.Words( "thickness" ) ) );
        Assert.True( SettingsSearch.Matches( "Ctrl+K", SettingsSearch.Words( "+k" ) ) );
        Assert.Empty( SettingsSearch.Spans( "the overlay opens", pen ) );
    }

    [Fact]
    public void ResultsWhoseLabelMatchesComeFirstInTheirSection( )
    {
        var overlay = SettingsSearch
            .Find( Defaults, "pen", ConfiguratorText.English )
            .Single( group => group.Section == "overlay" );

        Assert.Equal( "Controls dodge the pen", overlay.Results[0].Label );
        Assert.DoesNotContain( overlay.Results, result => result.Label == "Default mode" );
    }

    [Fact]
    public void MatchedSpansMergeOverlapsAndStayInOrder( )
    {
        ImmutableArray<(int Start, int Length)> spans = SettingsSearch.Spans( "Default thickness of the pen", SettingsSearch.Words( "thick thickn the" ) );

        Assert.Equal( [(8, 6), (21, 3)], spans );
        Assert.Empty( SettingsSearch.Spans( "abc", SettingsSearch.Words( "x" ) ) );
        Assert.Equal( [(0, 3)], SettingsSearch.Spans( "ABC", SettingsSearch.Words( "abc" ) ) );
    }

    [Fact]
    public void TheBackgroundSectionIsFoundOnlyByItsTitleAndDescription( )
    {
        var groups = SettingsSearch.Find( Defaults, "background service", text: ConfiguratorText.English );

        var group = Assert.Single( groups, found => found.Section == "background" );
        Assert.All( group.Results, result => Assert.Equal( SearchKind.Section, result.Kind ) );
    }
}
