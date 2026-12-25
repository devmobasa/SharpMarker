using System.Net;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Interaction;
using SharpMarker.Services.Updates;

namespace SharpMarker.Desktop.Tests;

/// <summary>The release check of the macOS and Windows apps over a fake feed. No test here reaches the network.</summary>
public sealed class UpdateCheckTests
{
    [AvaloniaFact]
    public async Task AnAutomaticCheckAnnouncesEachReleaseOnce( )
    {
        using var host = new UpdateHost( new( ) { UpdateCheck = true, UpdateCheckHours = 1 } );

        await host.CheckAsync( manual: false );
        host.Time.Advance( TimeSpan.FromHours( 2 ) );
        await host.CheckAsync( manual: false );

        Assert.Equal( 2, host.Feed.Calls );
        var notice = Assert.Single( host.Notices );
        Assert.StartsWith( "Wayscriber 99.0.0 is available", notice, StringComparison.Ordinal );
        Assert.Equal( "https://github.com/devmobasa/wayscriber/releases/tag/v99.0.0", host.Updates.Available?.Page );

        host.Feed.Version = "99.1.0";
        host.Time.Advance( TimeSpan.FromHours( 2 ) );
        await host.CheckAsync( manual: false );

        Assert.Equal( 2, host.Notices.Count );
    }

    [AvaloniaFact]
    public async Task ARestartRemembersTheAnnouncedReleaseAndWhenItLastAsked( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var time = new UpdateTime( );
        var settings = new DaemonConfig { UpdateCheck = true, UpdateCheckHours = 1 };
        using ( var first = new UpdateHost( settings, directory, time ) )
        {
            await first.CheckAsync( manual: false );
            Assert.Single( first.Notices );
        }

        using var second = new UpdateHost( settings, directory, time );
        await second.CheckAsync( manual: false );
        Assert.Equal( 0, second.Feed.Calls );

        time.Advance( TimeSpan.FromHours( 2 ) );
        await second.CheckAsync( manual: false );

        Assert.Equal( 1, second.Feed.Calls );
        Assert.Empty( second.Notices );
        Assert.NotNull( second.Updates.Available );
    }

    [AvaloniaTheory]
    [InlineData( false, false )]
    [InlineData( true, true )]
    public async Task NoAutomaticCheckRunsWithoutConsentOrWhileTheInkShows( bool consent, bool showing )
    {
        using var host = new UpdateHost( new( ) { UpdateCheck = consent } );
        host.Session.Profile.OverlayShowing = ( ) => showing;

        await host.CheckAsync( manual: false );

        Assert.Equal( 0, host.Feed.Calls );
        Assert.Empty( host.Notices );
    }

    [AvaloniaFact]
    public async Task ARequestedCheckAnswersWithoutConsentAndEndsItsActivity( )
    {
        using var host = new UpdateHost( new( ) );

        host.Session.Execute( CommandNames.CheckUpdates );
        await host.Updates.Work;

        Assert.Equal( "Checking for updates…", host.Notices[0] );
        Assert.StartsWith( "Wayscriber 99.0.0 is available", host.Notices[1], StringComparison.Ordinal );
        Assert.False( host.Session.Controller.State.Operations.IsBusy( OperationSlot.UpdateCheck ) );
        Assert.Contains( "Update checks: on request", host.Session.DescribeDebugInfo( ), StringComparison.Ordinal );
    }

    [AvaloniaFact]
    public async Task AFailedFeedAnswersARequestAndStaysQuietOtherwise( )
    {
        using var host = new UpdateHost( new( ) { UpdateCheck = true } );
        host.Feed.Status = HttpStatusCode.ServiceUnavailable;

        await host.CheckAsync( manual: false );
        Assert.Empty( host.Notices );

        await host.CheckAsync( manual: true );

        Assert.Equal( 2, host.Notices.Count );
        Assert.Contains( "503", host.Notices[1], StringComparison.Ordinal );
        Assert.Null( host.Updates.Available );
    }

    [AvaloniaFact]
    public async Task UnreadableUpdateSettingsHoldBackEveryCheck( )
    {
        using var host = new UpdateHost( new( ) { UpdateCheck = true } );
        host.Session.ApplyPreferences( host.Session.Preferences with { UpdateSettingsInvalid = true } );

        await host.CheckAsync( manual: false );
        await host.CheckAsync( manual: true );

        Assert.Equal( 0, host.Feed.Calls );
        Assert.Equal( "Update check skipped: fix the update settings first", Assert.Single( host.Notices ) );
    }

    [Fact]
    public void AProfileSaysWhenItsUpdateSettingsAreInvalid( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        File.WriteAllText( directory.File( "config.json" ), """{"daemon":{"updateCheck":"yes"}}""" );

        var preferences = new PreviewProfile( directory.Root ).Load( );

        Assert.True( preferences.UpdateSettingsInvalid );
        Assert.False( PreviewPreferenceComparison.AreSame( preferences, preferences with { UpdateSettingsInvalid = false } ) );
    }

    [AvaloniaFact]
    public async Task TheRunningAppLooksForDueChecksByItself( )
    {
        var timers = new ReadinessTestTime( );
        using var host = new UpdateHost( new( ) { UpdateCheck = true }, timers: timers );
        host.Updates.Start( );

        timers.Advance( ( int ) TimeSpan.FromMinutes( 1 ).TotalMilliseconds );
        EditingTestHost.Pump( );
        await host.Updates.Work;

        Assert.Equal( 1, host.Feed.Calls );
        Assert.Equal( 1, timers.ActiveTimers );
    }

    [AvaloniaFact]
    public async Task TheTrayOffersTheReleaseAndOpensItsPage( )
    {
        var launcher = new PageLauncher( );
        using var host = new UpdateHost( new( ), launcher: launcher );
        using var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, host.Session );
        using var tray = new PreviewMenu( Application.Current!, panel, host.Session );
        var item = tray.CreateMenu( ).Items.OfType<NativeMenuItem>( ).ElementAt( 1 );
        Assert.False( item.IsVisible );

        await host.CheckAsync( manual: true );
        Assert.True( item.IsVisible );
        Assert.Equal( "Update available: 99.0.0", item.Header );
        item.Command!.Execute( null );
        await launcher.Opened.Task.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );

        Assert.Equal( ("https://github.com/devmobasa/wayscriber/releases/tag/v99.0.0", PreviewOpenKind.Page), await launcher.Opened.Task );
        panel.Close( );
    }

    [AvaloniaFact]
    public void ASessionWithoutACheckPointsToTheReleasePage( )
    {
        using var session = new PreviewSession( );

        session.Execute( CommandNames.CheckUpdates );

        Assert.EndsWith( $"Get new versions from {ReleaseFeedClient.DefaultPage}.", session.Notice, StringComparison.Ordinal );
    }

    private sealed class UpdateHost : IDisposable
    {
        private readonly PreviewTemporaryDirectory? _owned;

        internal UpdateHost( DaemonConfig settings, PreviewTemporaryDirectory? directory = null, UpdateTime? time = null, TimeProvider? timers = null,
            IPreviewLauncher? launcher = null )
        {
            _owned = directory is null ? new( ) : null;
            var root = (directory ?? _owned!).Root;
            Time = time ?? new( );
            Session = new( new PreviewSessionServices { Launcher = launcher } );
            Session.ApplyPreferences( Session.Preferences with { Authored = Session.Preferences.Authored with { Daemon = settings } } );
            Updates = new( Session, new HttpClient( Feed ), AppPaths.ForProfile( root ).UpdateCheckRecord, timers ?? Time );
            Session.Links.Updates = Updates;
            Session.HostNoticeChanged += Notices.Add;
        }

        internal PreviewSession Session { get; }

        internal PreviewUpdateCheck Updates { get; }

        internal ReleaseFeed Feed { get; } = new( );

        internal UpdateTime Time { get; }

        internal List<string> Notices { get; } = [];

        internal Task CheckAsync( bool manual )
        {
            Updates.Check( manual );

            return Updates.Work;
        }

        public void Dispose( )
        {
            Session.Dispose( );
            _owned?.Dispose( );
        }
    }

    private sealed class UpdateTime : TimeProvider
    {
        private DateTimeOffset _now = new( 2030, 1, 1, 0, 0, 0, TimeSpan.Zero );

        internal void Advance( TimeSpan elapsed ) => _now += elapsed;

        public override DateTimeOffset GetUtcNow( ) => _now;
    }

    private sealed class ReleaseFeed : HttpMessageHandler
    {
        internal string Version { get; set; } = "99.0.0";

        internal HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

        internal int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync( HttpRequestMessage request, CancellationToken cancellationToken )
        {
            Calls++;
            var page = $"https://github.com/devmobasa/wayscriber/releases/tag/v{Version}";
            var document = $$"""{"tag_name":"v{{Version}}","html_url":"{{page}}"}""";

            return Task.FromResult( new HttpResponseMessage( Status ) { Content = new StringContent( document ) } );
        }
    }

    private sealed class PageLauncher : IPreviewLauncher
    {
        internal TaskCompletionSource<(string Target, PreviewOpenKind Kind)> Opened { get; } = new( TaskCreationOptions.RunContinuationsAsynchronously );

        public Task OpenAsync( string target, PreviewOpenKind kind, CancellationToken stop )
        {
            Opened.TrySetResult( (target, kind) );

            return Task.CompletedTask;
        }
    }
}
