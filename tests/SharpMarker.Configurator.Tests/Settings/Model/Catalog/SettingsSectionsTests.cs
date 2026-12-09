using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>The sidebar's grouping data.</summary>
public sealed class SettingsSectionsTests
{
    [Fact]
    public void RebuildIncludesTheCurrentPageAndDeduplicatesEmbeddedPagesWithOrdinalKeys( )
    {
        var pages = SettingsSections.PagesToRebuild( ["tablet", "touch", "overlay", "overlay", "Overlay"], "logging" );

        Assert.Equal( ["Overlay", "logging", "overlay", "tablet"], pages.Order( StringComparer.Ordinal ) );
    }

    [Fact]
    public void RebuildIncludesTheCurrentSectionsOwnerWhenNoPagesAreBuilt( )
    {
        var pages = SettingsSections.PagesToRebuild( [], "touch" );

        Assert.Equal( ["tablet"], pages );
    }

    [Fact]
    public void SectionsAreGroupedInTheDocumentedOrder( )
    {
        var groups = SettingsSections.Arrange( SettingsSections.Available( ) );

        Assert.Equal( ["Interface", "Overlay", "Drawing", "Output", "Shortcuts", "System"],
            groups.Select( group => ConfiguratorText.English.Settings.GroupEntries[group.Id] ) );
        Assert.Equal( ["ui"], groups[0].Sections );
        Assert.Equal( ["overlay", "toolbar", "clickHighlight", "inputHud", "passthrough", "renderProfiles"], groups[1].Sections );
        Assert.Equal( ["drawing", "tablet", "presets", "boards"], groups[2].Sections );
        Assert.Equal( ["capture", "pdf"], groups[3].Sections );
        Assert.Equal( ["keybindings"], groups[4].Sections );
        Assert.Equal( ["session", "daemon", "background", "performance", "logging", "diagnostics", "whats-new"], groups[5].Sections );
    }

    [Fact]
    public void EverySectionAppearsOnceAndNoneIsLost( )
    {
        var available = SettingsSections.Available( );
        var flat = SettingsSections.Flatten( SettingsSections.Arrange( available ) );

        Assert.Equal( available.Order( ), flat.Order( ) );
        Assert.Equal( 21, flat.Length );
    }

    [Fact]
    public void EveryConfigurationSectionHasExactlyOnePageIncludingEmbeddedSections( )
    {
        var owners = SettingsSections.Available( )
            .SelectMany( SettingsSections.OnPage )
            .Where( SettingsJson.Sections.Contains )
            .ToArray( );

        Assert.Equal( SettingsJson.Sections.Order( ), owners.Order( ) );
        Assert.Equal( owners.Length, owners.Distinct( StringComparer.Ordinal ).Count( ) );
        Assert.Equal( "tablet", SettingsSections.PageOf( "touch" ) );
        Assert.Equal( ["tablet", "touch"], SettingsSections.OnPage( "tablet" ) );
        Assert.DoesNotContain( "touch", SettingsSections.Available( ) );
    }

    [Fact]
    public void ASectionNoGroupNamesFollowsUnderMore( )
    {
        var groups = SettingsSections.Arrange( ["overlay", "future", "logging"] );

        Assert.Equal( ["Overlay", "System", "More"], groups.Select( group => ConfiguratorText.English.Settings.GroupEntries[group.Id] ) );
        Assert.Equal( ["future"], groups[2].Sections );
    }

    [Fact]
    public void AGroupWithNoSectionsIsLeftOut( )
    {
        var groups = SettingsSections.Arrange( ["capture"] );

        Assert.Equal( "Output", ConfiguratorText.English.Settings.GroupEntries[Assert.Single( groups ).Id] );
    }
}
