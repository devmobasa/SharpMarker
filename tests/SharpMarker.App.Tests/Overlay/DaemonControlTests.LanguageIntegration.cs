using SharpMarker.Config;
using SharpMarker.Proofs.Tray;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed partial class DaemonControlTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task ReloadPublishesTheSelectedTrayLanguageOnceOnTheBus( bool chinese )
    {
        using var bus = PrivateBus.Start( );
        using var host = new TrayHost( bus.Address );
        await Task.Run( host.Start, TestContext.Current.CancellationToken );
        var previous = Environment.GetEnvironmentVariable( "DBUS_SESSION_BUS_ADDRESS" );
        Environment.SetEnvironmentVariable( "DBUS_SESSION_BUS_ADDRESS", bus.Address );
        try
        {
            var languages = chinese ? ApplicationLanguages.Shipped : ApplicationTestLanguages.Create( );
            await using var owner = new LanguageOwner( ( ) => new Daemon( languages: languages, tray: true, tools: TestDesktopTools.Create( bus.Address ) ) );
            await owner.Run( daemon =>
            {
                daemon.Controller.Execute( CommandNames.RenameBoard, "Saved board 语言" );
                daemon.Controller.Execute( CommandNames.RenameScene, "Saved page 语言" );
                daemon.StartTray( );
            } );
            await host.Registered( );
            var original = await host.Layout( );
            await owner.Run( daemon =>
            {
                daemon.ReloadLanguage( UiLanguageNames.SimplifiedChinese );
                daemon.AfterOwnerStep( );
            } );

            var changed = await host.Layout( );
            Assert.Equal( original.Revision + 1, changed.Revision );
            Assert.Contains( changed.Root.All, item => item.Label == (chinese ? "显示叠层" : PseudoLocale.Expand( "Show overlay" )) );
            var tooltip = (await host.Properties( ))["ToolTip"].GetItem( 3 ).GetString( );
            Assert.Contains( "Saved board 语言", tooltip, StringComparison.Ordinal );
            Assert.Contains( "Saved page 语言", tooltip, StringComparison.Ordinal );
            Assert.Contains( chinese ? "隐藏" : "[!!", tooltip, StringComparison.Ordinal );
            Assert.DoesNotContain( "Page 1/", tooltip, StringComparison.Ordinal );
            await owner.Run( daemon =>
            {
                daemon.ReloadLanguage( UiLanguageNames.SimplifiedChinese );
                daemon.AfterOwnerStep( );
            } );

            Assert.Equal( changed.Revision, (await host.Layout( )).Revision );
        }
        finally
        {
            Environment.SetEnvironmentVariable( "DBUS_SESSION_BUS_ADDRESS", previous );
        }
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task NextShortcutRegistrationUsesTheLanguageSelectedByReload( bool chinese )
    {
        using var bus = PrivateBus.Start( );
        using var portal = await Task.Run( ( ) => StandInShortcutPortal.StartAsync( bus.Address ), TestContext.Current.CancellationToken );
        var previousBus = Environment.GetEnvironmentVariable( "DBUS_SESSION_BUS_ADDRESS" );
        var previousSession = Environment.GetEnvironmentVariable( "XDG_SESSION_ID" );
        var previousHyprland = Environment.GetEnvironmentVariable( "HYPRLAND_INSTANCE_SIGNATURE" );
        Environment.SetEnvironmentVariable( "DBUS_SESSION_BUS_ADDRESS", bus.Address );
        Environment.SetEnvironmentVariable( "XDG_SESSION_ID", null );
        Environment.SetEnvironmentVariable( "HYPRLAND_INSTANCE_SIGNATURE", null );
        try
        {
            var languages = chinese ? ApplicationLanguages.Shipped : ApplicationTestLanguages.Create( );
            await using var owner = new LanguageOwner( ( ) => new Daemon( languages: languages ) );
            await owner.Run( daemon =>
            {
                daemon.ReloadLanguage( UiLanguageNames.SimplifiedChinese );
                daemon.StartShortcuts( );
            } );

            await portal.Bound.WaitAsync( TimeSpan.FromSeconds( 10 ), TestContext.Current.CancellationToken );
            Assert.Equal( 5, portal.Descriptions.Count );
            Assert.All( portal.Descriptions.Values, description =>
                Assert.True( chinese ? description.Any( value => value is >= '一' and <= '鿿' ) : description.StartsWith( "[!!", StringComparison.Ordinal ) ) );
        }
        finally
        {
            Environment.SetEnvironmentVariable( "DBUS_SESSION_BUS_ADDRESS", previousBus );
            Environment.SetEnvironmentVariable( "XDG_SESSION_ID", previousSession );
            Environment.SetEnvironmentVariable( "HYPRLAND_INSTANCE_SIGNATURE", previousHyprland );
        }
    }
}
