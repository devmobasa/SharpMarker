using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Platform;
using Avalonia.Threading;
using SharpMarker.Config;
using MouseButton = Avalonia.Input.MouseButton;

namespace SharpMarker.Desktop.Tests;

public sealed class PlatformLanguageTests
{
    [AvaloniaFact]
    public async Task APlatformLanguageChangeDoesNotCheckpointRecovery( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var platform = new PreferredLanguage( "en-GB" );
        using var session = new PreviewSession( new PreviewSessionServices { PlatformSettings = platform, ReadEnvironment = _ => null } );
        using var panel = PanelTestFactory.Create( true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ) );
        try
        {
            panel.Show( );
            EditingTestHost.Pump( );
            await panel.InitializeRecoveryAsync( );
            Assert.True( session.Controller.State.Config.Session.Save );
            var primary = directory.File( LegacyCheckpointImporter.PrimaryFile );
            Assert.False( File.Exists( primary ) );

            platform.ChangeTo( "zh-Hans-CN" );
            var elapsed = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
            using var timer = DispatcherTimer.RunOnce( ( ) => elapsed.SetResult( ), TimeSpan.FromSeconds( 2 ) );
            await elapsed.Task.WaitAsync( TestContext.Current.CancellationToken );
            await panel.CloseRecoveryAsync( );

            Assert.Equal( "zh-CN", session.Controller.UiText.Language );
            Assert.False( File.Exists( primary ) );
        }
        finally
        {
            panel.Dispose( );
            panel.Close( );
        }
    }

    [AvaloniaFact]
    public void APlatformLanguageChangeRollsBackTheToolbarGrip( )
    {
        var platform = new PreferredLanguage( "en-GB" );
        using var session = new PreviewSession( new PreviewSessionServices { PlatformSettings = platform, ReadEnvironment = _ => null } );
        using var host = new EditingTestHost( session: session );
        var original = session.Controller.State.Toolbar;
        var toolbar = host.Toolbar;
        var grip = toolbar.Layout.Find( "grip" )!.Bounds.Center + toolbar.Shift;
        var start = new Point( grip.X, grip.Y );
        var end = start + new Vector( 80, 120 );
        host.Window.MouseDown( start, MouseButton.Left );
        host.Window.MouseMove( end );
        Assert.NotEqual( original, session.Controller.State.Toolbar );

        platform.ChangeTo( "zh-Hans-CN" );
        host.Window.MouseUp( end, MouseButton.Left );

        Assert.Equal( "zh-CN", session.Controller.UiText.Language );
        Assert.Equal( original, session.Controller.State.Toolbar );
    }

    [Fact]
    public void UsesThePlatformTagOnStartupAndReappliesItWithoutSaving( )
    {
        var platform = new PreferredLanguage( "zh-Hans-CN" );
        using var session = new PreviewSession( new PreviewSessionServices { PlatformSettings = platform, ReadEnvironment = _ => null } );
        Assert.Equal( "zh-CN", session.Controller.UiText.Language );

        var writes = 0;
        var redraws = 0;
        session.SettingsChanged += _ => writes++;
        session.Profile.LanguageChanged += ( ) => redraws++;
        session.Execute( CommandNames.PickScreenColor );
        var cursor = "";
        session.CursorRequested += shape => cursor = shape;

        platform.ChangeTo( "en-GB" );

        Assert.Equal( "en", session.Controller.UiText.Language );
        Assert.Equal( "default", cursor );
        Assert.Equal( 0, writes );
        Assert.Equal( 1, redraws );
        Assert.Equal( UiLanguageNames.Automatic, session.Preferences.Authored.Ui.Language );
    }

    [Theory]
    [InlineData( "en", null )]
    [InlineData( "auto", "en_GB.UTF-8" )]
    public void AnExplicitOrPosixLanguageWinsWhenThePlatformChanges( string setting, string? lang )
    {
        var platform = new PreferredLanguage( "en-GB" );

        using var session = new PreviewSession( new PreviewSessionServices
        {
            PlatformSettings = platform,
            ReadEnvironment = name => name == "LANG" ? lang : null
        } );

        var preferences = PreviewPreferences.Defaults;
        var authored = preferences.Authored;
        session.ApplyPreferences( preferences with { Authored = authored with { Ui = authored.Ui with { Language = setting } } } );
        var redraws = 0;
        session.Profile.LanguageChanged += ( ) => redraws++;

        platform.ChangeTo( "zh-Hans-CN" );

        Assert.Equal( "en", session.Controller.UiText.Language );
        Assert.Equal( 0, redraws );
    }

    [Fact]
    public void DisposalUnsubscribesFromThePlatform( )
    {
        var platform = new PreferredLanguage( "zh-Hans-CN" );
        var session = new PreviewSession( new PreviewSessionServices { PlatformSettings = platform, ReadEnvironment = _ => null } );
        Assert.True( platform.HasSubscriber );
        session.Dispose( );

        Assert.False( platform.HasSubscriber );
    }

    private sealed class PreferredLanguage( string language ) : DefaultPlatformSettings
    {
        public override string PreferredApplicationLanguage => language;

        public override event EventHandler? PreferredApplicationLanguageChanged;

        internal bool HasSubscriber => PreferredApplicationLanguageChanged is not null;

        internal void ChangeTo( string value )
        {
            language = value;
            PreferredApplicationLanguageChanged?.Invoke( this, EventArgs.Empty );
        }
    }
}
