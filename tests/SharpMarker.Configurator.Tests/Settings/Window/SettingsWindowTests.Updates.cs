using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed partial class SettingsWindowTests
{
    [AvaloniaFact]
    public async Task ReleaseFeedRowsSaveTheUrlAndPreReleaseChoice( )
    {
        await With( async ( window, _, paths ) =>
        {
            EditorTests.SelectSection( window, "daemon" );
            AboutWindowTests.Find<Expander>( window, "settings_card_daemon_advanced" ).IsExpanded = true;
            window.UpdateLayout( );
            var url = AboutWindowTests.Find<TextBox>( window, FieldNames.Of( "daemon", "updateFeedUrl" ) );
            var preReleases = AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( "daemon", "updateIncludePreReleases" ) );
            Assert.True( url.Focus( ) );
            Type( url, "https://updates.example/latest.json" );
            preReleases.IsChecked = true;
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, EditorNames.Save ) );
            await Until( ( ) => !AboutWindowTests.Find<Button>( window, EditorNames.Save ).IsVisible );
            var saved = new ConfigurationStore( paths ).Load( );

            Assert.Empty( saved.Issues );
            Assert.Equal( "https://updates.example/latest.json", saved.Config.Daemon.UpdateFeedUrl );
            Assert.True( saved.Config.Daemon.UpdateIncludePreReleases );
        } );
    }

    [AvaloniaFact]
    public async Task TheUpdateNotificationRowIsOnByDefaultAndSavesItsChoice( )
    {
        await With( async ( window, _, paths ) =>
        {
            EditorTests.SelectSection( window, "daemon" );
            var notify = AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( "daemon", "updateNotify" ) );
            Assert.True( notify.IsChecked );
            notify.IsChecked = false;
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, EditorNames.Save ) );
            await Until( ( ) => !AboutWindowTests.Find<Button>( window, EditorNames.Save ).IsVisible );
            var saved = new ConfigurationStore( paths ).Load( );

            Assert.Empty( saved.Issues );
            Assert.False( saved.Config.Daemon.UpdateNotify );
        } );
    }
}
