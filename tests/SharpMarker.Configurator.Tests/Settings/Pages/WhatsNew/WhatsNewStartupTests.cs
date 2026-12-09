using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using SharpMarker.Config;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Configurator.Tests;

public sealed class WhatsNewStartupTests
{
    [AvaloniaTheory]
    [InlineData( false, "What's new", "Version" )]
    [InlineData( true, "更新内容", "版本" )]
    public async Task AnAutomaticCardFocusesItsLocalizedHeadingAndKeepsTheFindShortcut( bool chinese, string title, string versionLabel )
    {
        var text = ConfiguratorTestText.ForScenario( chinese ? null : false );
        await SettingsWindowTests.WithText( ConfiguratorText.English, async ( window, document, paths ) =>
        {
            WhatsNewStore.Seed( paths, "1.0.0" );
            var focused = new List<IInputElement?>( );
            window.GotFocus += ( _, change ) => focused.Add( change.NewFocusedElement );

            var section = EditorApplication.TakeWhatsNewSection( paths, "1.0.1", section: null, search: null );
            await document.LoadAsync( );
            window.AcceptLoaded( text, section );
            window.IsEnabled = true;
            await AboutWindowTests.Settle( );

            var heading = AboutWindowTests.Find<TextBlock>( window, EditorNames.PageTitle );
            var peer = ControlAutomationPeer.CreatePeerForElement( heading )!;
            var build = BuildInfo.Parse( CompanionLaunch.OwnBuild );
            Assert.Equal( title, heading.Text );
            Assert.True( peer.HasKeyboardFocus( ) );
            Assert.Same( heading, focused.FirstOrDefault( ) );
            Assert.Single( focused, item => ReferenceEquals( item, heading ) );
            Assert.Equal( title, peer.GetName( ) );
            Assert.Equal( $"{versionLabel} {build.Version}", peer.GetHelpText( ) );

            window.KeyPress( Key.F, RawInputModifiers.Control, PhysicalKey.F, null );

            Assert.Equal( EditorNames.SettingsSearch, (window.FocusManager!.GetFocusedElement( ) as Control)?.Name );
            Assert.Null( EditorApplication.TakeWhatsNewSection( paths, "1.0.1", section: null, search: null ) );
        }, loading: true );
    }

    [AvaloniaFact]
    public async Task AnExplicitCardKeepsFocusInSearch( )
    {
        await SettingsWindowTests.With( ( window, _, _ ) =>
        {
            window.AcceptLoaded( ConfiguratorText.English );

            Assert.Equal( "What's new", SettingsSearchWindowTests.PageTitle( window ) );
            Assert.Equal( EditorNames.SettingsSearch, (window.FocusManager!.GetFocusedElement( ) as Control)?.Name );

            return Task.CompletedTask;
        }, section: ConfiguratorSections.WhatsNew );
    }

    [Theory]
    [InlineData( "ui", null, "whats-new" )]
    [InlineData( "whats-new", null, null )]
    [InlineData( "whats-new", "palette", "whats-new" )]
    [InlineData( null, "palette", "whats-new" )]
    public void OnlyAnExplicitReleaseCardUsesUpTheAutomaticCard( string? section, string? search, string? nextSection )
    {
        var root = Directory.CreateTempSubdirectory( "sm-whats-new-opening-" );
        try
        {
            var paths = AppPaths.ForProfile( root.FullName );
            WhatsNewStore.Seed( paths, "1.0.0" );

            var automatic = EditorApplication.TakeWhatsNewSection( paths, "1.0.1", section, search );

            Assert.Null( automatic );
            Assert.Equal( nextSection, EditorApplication.TakeWhatsNewSection( paths, "1.0.1", section: null, search: null ) );
        }
        finally
        {
            root.Delete( recursive: true );
        }
    }
}
