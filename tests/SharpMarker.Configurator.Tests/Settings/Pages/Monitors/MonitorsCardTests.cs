using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>The Overlay page's Monitors card: the monitor that keeps the toolbar, and removing or forgetting monitors' roles.</summary>
public sealed class MonitorsCardTests
{
    private static readonly AppConfig TwoMonitors = new( )
    {
        Overlay = new( )
        {
            UseSeveralMonitors = true,
            Monitors = new( )
            {
                Roles = [new( ) { Name = "left", Output = "DP-3" }, new( ) { Name = "projector", Make = "Epson", Model = "EB-W49" }]
            }
        }
    };

    private static T Find<T>( Window window, string name ) where T : Control => AboutWindowTests.Find<T>( window, name );

    [AvaloniaFact]
    public async Task TheToolbarMonitorIsChosenAmongTheRolesAndFollowsThePointerByDefault( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            document.Update( _ => TwoMonitors );
            window.Rebuild( );
            EditorTests.SelectSection( window, SettingsCatalogNames.Overlay );

            var choice = Find<ComboBox>( window, "MonitorsToolbar" );
            Assert.Equal( ["Follows the pointer", "left", "projector"], choice.Items.Cast<string>( ) );
            Assert.Equal( 0, choice.SelectedIndex );

            choice.SelectedIndex = 2;
            Assert.Equal( "projector", document.Config.Overlay.Monitors.Toolbar );

            choice.SelectedIndex = 0;
            Assert.Null( document.Config.Overlay.Monitors.Toolbar );

            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task ChangedSettingsListsTheCardsEditsOpensTheCardAndResetsThem( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            document.Update( _ => TwoMonitors with
            {
                Overlay = TwoMonitors.Overlay with { Monitors = TwoMonitors.Overlay.Monitors with { Toolbar = "projector" } }
            } );

            window.Rebuild( );
            AboutWindowTests.Click( Find<Button>( window, "changed_settings" ) );

            var row = Find<Button>( window, "changed_overlay_monitors" );
            var captions = row
                .GetVisualDescendants( )
                .OfType<TextBlock>( )
                .Select( block => block.Text )
                .ToArray( );

            Assert.Contains( "Monitors", captions );
            Assert.Contains( "Toolbar monitor: projector; 2 roles", captions );
            Assert.Contains( "default Toolbar monitor: Follows the pointer; 0 roles", captions );

            var reset = window
                .GetVisualDescendants( )
                .OfType<Button>( )
                .Single( button => AutomationProperties.GetName( button ) == "Reset Monitors to default" );

            AboutWindowTests.Click( reset );
            Assert.Equal( new MonitorsConfig( ), document.Config.Overlay.Monitors );
            Assert.True( document.Config.Overlay.UseSeveralMonitors );

            document.Update( _ => TwoMonitors );
            window.Rebuild( );
            AboutWindowTests.Click( Find<Button>( window, "changed_settings" ) );
            AboutWindowTests.Click( Find<Button>( window, "changed_overlay_monitors" ) );
            Assert.True( Find<ComboBox>( window, "MonitorsToolbar" ).IsVisible );

            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task RemovingTheToolbarsMonitorLetsTheToolbarFollowThePointerAndForgettingClearsEveryRole( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            document.Update( _ => TwoMonitors with
            {
                Overlay = TwoMonitors.Overlay with { Monitors = TwoMonitors.Overlay.Monitors with { Toolbar = "projector" } }
            } );

            window.Rebuild( );
            EditorTests.SelectSection( window, SettingsCatalogNames.Overlay );

            Find<Button>( window, "MonitorsRemove.projector" )
                .RaiseEvent( new RoutedEventArgs( Button.ClickEvent ) );

            Assert.Equal( ["left"], document.Config.Overlay.Monitors.Roles.Select( role => role.Name ) );
            Assert.Null( document.Config.Overlay.Monitors.Toolbar );

            Find<Button>( window, "MonitorsForget" )
                .RaiseEvent( new RoutedEventArgs( Button.ClickEvent ) );

            Assert.Equal( ["left"], document.Config.Overlay.Monitors.Roles.Select( role => role.Name ) );
            Assert.True( Find<Button>( window, "MonitorsForget_confirm" ).IsEffectivelyVisible );

            Find<Button>( window, "MonitorsForget_confirm" )
                .RaiseEvent( new RoutedEventArgs( Button.ClickEvent ) );

            Assert.Empty( document.Config.Overlay.Monitors.Roles );
            Assert.False( Find<Button>( window, "MonitorsForget" ).IsEnabled );

            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task AnEditElsewhereOnTheOverlayPageKeepsTheRolesAndTheirControls( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            document.Update( _ => TwoMonitors );
            window.Rebuild( );
            EditorTests.SelectSection( window, SettingsCatalogNames.Overlay );
            var remove = Find<Button>( window, MonitorsNames.Remove( "left" ) );
            var choices = Find<ComboBox>( window, MonitorsNames.Toolbar ).ItemsSource;
            var status = Find<CheckBox>( window, FieldNames.Of( SettingsCatalogNames.Overlay, "showStatusBar" ) );

            status.IsChecked = !status.IsChecked;

            Assert.False( document.Config.Overlay.ShowStatusBar );
            Assert.Same( remove, Find<Button>( window, MonitorsNames.Remove( "left" ) ) );
            Assert.Same( choices, Find<ComboBox>( window, MonitorsNames.Toolbar ).ItemsSource );
            await Task.CompletedTask;
        } );
    }
}
