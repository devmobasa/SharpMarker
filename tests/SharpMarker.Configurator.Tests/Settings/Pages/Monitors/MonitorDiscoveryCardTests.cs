using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class MonitorDiscoveryCardTests
{
    internal static readonly ConnectedOutput Matched = new( 1, "DP-1", "Desk monitor", "Dell", "U2720Q", new( -1920, 0, 1920, 1080 ), 1, "desk", false );

    internal static readonly ConnectedOutput Joining = new( 2, "HDMI-A-1", "Projector", "Epson", "EB-W49", new( 0, 0, 1280, 720 ), 2, null, true );

    internal static readonly ConnectedOutput LeftOut = new( 3, "DP-2", "No logical geometry", null, null, null, 1, null, false );

    internal static readonly AppConfig Settings = new( )
    {
        Overlay = new( )
        {
            UseSeveralMonitors = true,
            Monitors = new( ) { IncludeNew = true, Roles = [new( ) { Name = "desk", Make = "Dell", Model = "U2720Q" }] }
        }
    };

    [AvaloniaFact]
    public async Task DiscoveryRefreshesWithoutChangingTheDraftAndSurvivesPageRebuilds( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            document.Update( _ => Settings );
            window.Rebuild( );
            EditorTests.SelectSection( window, ConfiguratorSections.Overlay );
            var authored = ConfigurationStore.Format( document.Config );
            var requests = new List<MonitorDiscoveryRequest>( );
            window.MonitorSettings.Request = requests.Add;
            window.MonitorSettings.Update( new( 1, true, [Matched, Joining, LeftOut] ) );
            Assert.Contains( "Role: desk", Captions( window ) );
            Assert.Contains( "Joins while connected", Captions( window ) );
            Assert.Contains( "Left out", Captions( window ) );
            Assert.Contains( "Epson EB-W49 · Size 1280 × 720 · Scale 2× · Position 0, 0", Captions( window ) );

            window.MonitorSettings.Update( new( 1, true, [Matched] ) );
            Assert.DoesNotContain( "Projector", Captions( window ) );
            window.Rebuild( );
            Assert.Contains( "Role: desk", Captions( window ) );
            Assert.Equal( authored, ConfigurationStore.Format( document.Config ) );
            Assert.Empty( requests );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task IncludeNewAndGiveRoleEditOnlyTheDraftUsingMakeAndModelOrTheConnector( )
    {
        await SettingsWindowTests.With( async ( window, document, paths ) =>
        {
            document.Update( _ => Settings );
            window.Rebuild( );
            EditorTests.SelectSection( window, ConfiguratorSections.Overlay );
            var diskBefore = File.Exists( document.WritePath ) ? File.ReadAllText( document.WritePath ) : null;
            var requests = new List<MonitorDiscoveryRequest>( );
            window.MonitorSettings.Request = requests.Add;
            window.MonitorSettings.Update( new( 1, true, [Matched, Joining, LeftOut] ) );
            var include = AboutWindowTests.Find<CheckBox>( window, MonitorsNames.IncludeNew );
            include.IsChecked = false;
            Assert.False( document.Config.Overlay.Monitors.IncludeNew );
            Assert.DoesNotContain( "Joins while connected", Captions( window ) );
            Assert.False( requests.Last( ).Monitors.IncludeNew );

            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, MonitorsNames.GiveRole( Joining.Id ) ) );
            var projector = document.Config.Overlay.Monitors.Roles.Last( );
            Assert.Equal( new MonitorRole { Name = "HDMI-A-1", Make = "Epson", Model = "EB-W49" }, projector );
            Assert.Equal( projector, requests.Last( ).Monitors.Roles.Last( ) );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, MonitorsNames.GiveRole( Joining.Id ) ) );
            Assert.Equal( 2, document.Config.Overlay.Monitors.Roles.Length );

            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, MonitorsNames.GiveRole( LeftOut.Id ) ) );
            Assert.Equal( new MonitorRole { Name = "DP-2", Output = "DP-2" }, document.Config.Overlay.Monitors.Roles.Last( ) );
            Assert.True( document.Dirty );
            Assert.Equal( diskBefore, File.Exists( document.WritePath ) ? File.ReadAllText( document.WritePath ) : null );
            Assert.True( await document.SaveAsync( ) );
            var saved = new ConfigurationStore( paths, document.WritePath ).Load( );
            Assert.Equal( document.Config.Overlay.Monitors, saved.Config.Overlay.Monitors );
        } );
    }

    [AvaloniaFact]
    public async Task RemovingAPendingRoleEnablesGivingItAgainWithoutAnotherDiscoverySnapshot( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            document.Update( _ => Settings );
            window.Rebuild( );
            EditorTests.SelectSection( window, ConfiguratorSections.Overlay );
            window.MonitorSettings.Update( new( 1, true, [Matched, Joining] ) );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, MonitorsNames.GiveRole( Joining.Id ) ) );
            Assert.False( AboutWindowTests.Find<Button>( window, MonitorsNames.GiveRole( Joining.Id ) ).IsEnabled );

            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, MonitorsNames.Remove( "HDMI-A-1" ) ) );
            var give = AboutWindowTests.Find<Button>( window, MonitorsNames.GiveRole( Joining.Id ) );
            Assert.True( give.IsEnabled );
            AboutWindowTests.Click( give );
            Assert.Equal( 2, document.Config.Overlay.Monitors.Roles.Length );
            await Task.CompletedTask;
        } );
    }

    /// <summary>
    /// Two identical monitors share a make and model, so a role by them would match both and the overlay would refuse it, leaving both out.
    /// The role names the connector instead. A discovery resolved from the draft before the role arrived does not offer the action again.
    /// </summary>
    [AvaloniaFact]
    public async Task AnIdenticalMonitorsRoleNamesItsConnectorAndIsGivenOnce( )
    {
        var left = new ConnectedOutput( 4, "DP-3", "Left twin", "LG", "27UL850", new( 0, 0, 1920, 1080 ), 1, null, true );
        var right = new ConnectedOutput( 5, "DP-4", "Right twin", "LG", "27UL850", new( 1920, 0, 1920, 1080 ), 1, null, true );
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            document.Update( _ => Settings );
            window.Rebuild( );
            EditorTests.SelectSection( window, ConfiguratorSections.Overlay );
            window.MonitorSettings.Update( new( 1, true, [Matched, left, right] ) );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, MonitorsNames.GiveRole( left.Id ) ) );

            var given = Assert.Single( document.Config.Overlay.Monitors.Roles, role => role.Name != "desk" );
            Assert.Equal( "DP-3", given.Output );
            Assert.Null( given.Make );

            window.MonitorSettings.Update( new( 1, true, [Matched, left, right] ) );
            Assert.False( AboutWindowTests.Find<Button>( window, MonitorsNames.GiveRole( left.Id ) ).IsEnabled );
            Assert.True( AboutWindowTests.Find<Button>( window, MonitorsNames.GiveRole( right.Id ) ).IsEnabled );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task StandaloneShowsWhyDiscoveryIsUnavailableAndForgettingPreservesIncludeNew( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            document.Update( _ => Settings );
            window.Rebuild( );
            EditorTests.SelectSection( window, ConfiguratorSections.Overlay );
            Assert.Contains( "Monitor discovery is unavailable while Wayscriber is not running.", Captions( window ) );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, MonitorsNames.Forget ) );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, MonitorsNames.Forget + ConfirmAction.ConfirmSuffix ) );
            Assert.True( document.Config.Overlay.Monitors.IncludeNew );
            Assert.Empty( document.Config.Overlay.Monitors.Roles );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task TheIncludeSwitchAndRoleActionWorkFromTheKeyboard( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            document.Update( _ => Settings );
            window.Height = 1300;
            window.Rebuild( );
            EditorTests.SelectSection( window, ConfiguratorSections.Overlay );
            window.MonitorSettings.Update( new( 1, true, [Matched, Joining] ) );
            var include = AboutWindowTests.Find<CheckBox>( window, MonitorsNames.IncludeNew );
            include.Focus( NavigationMethod.Tab );
            window.KeyPress( Key.Space, RawInputModifiers.None, PhysicalKey.Space, null );
            window.KeyRelease( Key.Space, RawInputModifiers.None, PhysicalKey.Space, null );
            Assert.False( document.Config.Overlay.Monitors.IncludeNew );

            var give = AboutWindowTests.Find<Button>( window, MonitorsNames.GiveRole( Joining.Id ) );
            give.Focus( NavigationMethod.Tab );
            window.KeyPress( Key.Space, RawInputModifiers.None, PhysicalKey.Space, null );
            window.KeyRelease( Key.Space, RawInputModifiers.None, PhysicalKey.Space, null );
            Assert.Equal( 2, document.Config.Overlay.Monitors.Roles.Length );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaTheory]
    [InlineData( null )]
    [InlineData( "" )]
    public async Task AnUnnamedMonitorGetsAUniqueRoleFromItsModel( string? name )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            var monitors = Settings.Overlay.Monitors;
            var roles = monitors.Roles.Add( new( ) { Name = "EB-W49", Output = "disconnected" } );
            document.Update( _ => Settings with { Overlay = Settings.Overlay with { Monitors = monitors with { Roles = roles } } } );
            window.Rebuild( );
            EditorTests.SelectSection( window, ConfiguratorSections.Overlay );
            window.MonitorSettings.Update( new( 1, true, [Joining with { Name = name }] ) );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, MonitorsNames.GiveRole( Joining.Id ) ) );

            Assert.Equal( new MonitorRole { Name = "EB-W49-1", Make = "Epson", Model = "EB-W49" }, document.Config.Overlay.Monitors.Roles.Last( ) );
            await Task.CompletedTask;
        } );
    }

    private static string?[] Captions( Window window ) => [.. window.GetVisualDescendants( ).OfType<TextBlock>( ).Select( text => text.Text )];
}
