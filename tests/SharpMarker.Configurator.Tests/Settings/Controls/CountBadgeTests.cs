using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>Sidebar counts as badges: changed-settings counts in the accent and hidden at zero, search result counts in grey.</summary>
public sealed class CountBadgeTests
{
    [AvaloniaFact]
    public async Task AChangedCountShowsOnlyWhileTheSectionHasChangesAndUsesTheChangedBadge( )
    {
        await PresetsTestHost.Run( host =>
        {
            var badge = Badge( host.Find<ListBoxItem>( "section_drawing" ) );
            Assert.Equal( CountKind.Changed, badge.Kind );
            Assert.Null( badge.Text );

            host.Find<NumericUpDown>( "drawing_defaultThickness" ).Value = 12;
            Assert.Equal( "1", Badge( host.Find<ListBoxItem>( "section_drawing" ) ).Text );

            host.Click( "reset_drawing_defaultThickness" );
            SettingsWindowTests.EndFrame( );
            Assert.Null( Badge( host.Find<ListBoxItem>( "section_drawing" ) ).Text );

            return Task.CompletedTask;
        }, section: SettingsCatalogNames.Drawing );
    }

    [AvaloniaFact]
    public async Task SearchScopesCountTheirResultsWithTheResultsBadge( )
    {
        await PresetsTestHost.Run( host =>
        {
            host.Find<TextBox>( EditorNames.SettingsSearch ).Text = "thickness";
            host.Window.UpdateLayout( );
            var scope = host.Find<ListBoxItem>( EditorNames.SearchScope( "drawing" ) );

            var badge = Badge( scope );
            Assert.Equal( CountKind.Results, badge.Kind );
            Assert.False( string.IsNullOrEmpty( badge.Text ) );
            Assert.False( host.Find<Button>( "changed_settings" ).IsVisible );

            host.Find<TextBox>( EditorNames.SettingsSearch ).Text = "";
            Assert.True( host.Find<Button>( "changed_settings" ).IsVisible );

            return Task.CompletedTask;
        }, section: SettingsCatalogNames.Drawing );
    }

    private static CountBadge Badge( Control item ) => item
        .GetVisualDescendants( )
        .OfType<CountBadge>( )
        .Single( );
}
