using System.Reflection;
using System.Runtime.Versioning;
using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

/// <summary>
/// The overlay's About command through the real application owner, a fake compositor and a stand-in companion: the same
/// interactive helper lifecycle as Settings, with no desktop or real window.
/// </summary>
[Collection( "Native overlay" )]
[SupportedOSPlatform( "linux" )]
public sealed class AboutLifecycleTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    private const string Unmapped = "wl_surface.attach null";

    [Theory]
    [InlineData( CommandNames.OpenAbout, OperationSlot.About, "About closed" )]
    [InlineData( CommandNames.OpenConfigurator, OperationSlot.Configurator, "Settings closed" )]
    public void HiddenTrayCompanionsUseTheirOwnerPipeWithoutShowingAnOverlay( string command, OperationSlot slot, string notice )
    {
        using var companion =
            new StandInTool( "printf '{\"event\":\"ready\"}\\n'\ntouch \"$0.ready\"\n" + "while [ ! -e \"$0.close\" ]; do sleep .05; done\nexit 0\n",
                "SharpMarker.Configurator" );

        using var host = new Host( companion.Folder );
        host.Hide( );
        host.Tray( command );
        host.DrainUntil( ( ) => File.Exists( companion.Path + ".ready" ) );
        Assert.Null( host.Overlay );
        Assert.True( host.Controller.State.Operations.IsBusy( slot ) );

        File.WriteAllText( companion.Path + ".close", "" );
        host.DrainUntil( ( ) => !host.Controller.State.Operations.IsBusy( slot ) );
        Assert.Equal( notice, host.Controller.State.Notices.Text );
        Assert.Null( host.Overlay );
    }

    [Theory]
    [InlineData( UiLanguageNames.English, "About closed" )]
    [InlineData( UiLanguageNames.SimplifiedChinese, "关于已关闭" )]
    public void AboutUnmapsTheOverlayWithTheOverlaysBuildAndRemapsWhenTheWindowCloses( string language, string notice )
    {
        using var companion =
            new StandInTool(
                """
                printf '%s\n' "$@" > "$0.args.tmp"
                mv "$0.args.tmp" "$0.args"
                printf '{"event":"ready"}\n'
                while [ ! -e "$0.close" ]; do sleep .05; done
                exit 0
                """,
                "SharpMarker.Configurator" );

        using var host = new Host( companion.Folder, language );

        host.Open( );
        host.PumpUntil( ( ) => host.Server.Requests.Contains( Unmapped ) && File.Exists( companion.Path + ".args" ) );

        Assert.Equal( ["--owner-pipe", "--about", "--app-build", AppBuild.InformationalVersion!, "--ui-language", language],
            File.ReadAllLines( companion.Path + ".args" ) );
        Assert.True( host.Controller.State.Operations.IsBusy( OperationSlot.About ) );
        Assert.False( host.RemappedAfterUnmap( ) );

        File.WriteAllText( companion.Path + ".close", "" );
        host.PumpUntil( ( ) => !host.Controller.State.Operations.IsBusy( OperationSlot.About ) && host.RemappedAfterUnmap( ) );

        Assert.Equal( notice, host.Controller.State.Notices.Text );
        Assert.DoesNotContain( "about", host.Controller.State.Surfaces.Items.Select( surface => surface.Id.Value ) );
    }

    [Fact]
    public void TextTheWindowStillOwnedIsKeptBeforeTheOverlayReturns( )
    {
        using var companion =
            new StandInTool(
                "printf '{\"event\":\"ready\"}\\n'\n" + "printf '{\"event\":\"clipboard\",\"text\":\"Wayscriber\\\\nVersion: 0.1.0\"}\\n'\nexit 0\n",
                "SharpMarker.Configurator" );

        using var host = new Host( companion.Folder );

        host.Open( );
        host.PumpUntil( ( ) => !host.Controller.State.Operations.IsBusy( OperationSlot.About ) && host.RemappedAfterUnmap( ) );

        Assert.Equal( "About closed", host.Controller.State.Notices.Text );
        Assert.Equal( "Wayscriber\nVersion: 0.1.0", File.ReadAllText( host.ClipboardWriter + ".bytes" ) );
    }

    [Fact]
    public void HidingTheOverlayClosesAboutThroughItsOwnerPipeAndItsLateResultCannotShowTheOverlay( )
    {
        using var companion =
            new StandInTool( "printf '{\"event\":\"ready\"}\\n'\ntouch \"$0.ready\"\nread line || true\n" + "touch \"$0.closed\"\nsleep .3\nexit 0\n",
                "SharpMarker.Configurator" );

        using var host = new Host( companion.Folder );

        host.Open( );
        host.PumpUntil( ( ) => File.Exists( companion.Path + ".ready" ) );
        host.Hide( );

        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds( 10 );
        while ( !File.Exists( companion.Path + ".closed" ) && DateTime.UtcNow < deadline )
        {
            Thread.Sleep( 10 );
        }

        Assert.True( File.Exists( companion.Path + ".closed" ), "Hiding must end the About window's owner pipe" );
        host.DrainUntil( ( ) => host.Workers == 0 );

        Assert.Null( host.Overlay );
        Assert.False( host.Controller.State.Operations.IsBusy( OperationSlot.About ) );
        Assert.DoesNotContain( "About", host.Controller.State.Notices.Text ?? "", StringComparison.Ordinal );
    }

    [Fact]
    public void AMissingCompanionIsAVisibleFailureAndTheOverlayStaysMapped( )
    {
        var empty = Directory.CreateTempSubdirectory( "sm-about-bundle-" );
        try
        {
            using var host = new Host( empty.FullName );

            host.Open( );
            host.PumpUntil( ( ) => !host.Controller.State.Operations.IsBusy( OperationSlot.About ) );

            Assert.Equal( "About companion is missing from this application bundle", host.Controller.State.Notices.Text );
            Assert.DoesNotContain( Unmapped, host.Server.Requests );
        }
        finally
        {
            empty.Delete( true );
        }
    }

    [Fact]
    public void AWindowThatFailsToStartIsReportedAndTheOverlayReturns( )
    {
        using var companion = new StandInTool( "printf '{\"event\":\"failed\",\"reason\":\"cannot open display\"}\\n'\nexit 1\n", "SharpMarker.Configurator" );
        using var host = new Host( companion.Folder );

        host.Open( );
        host.PumpUntil( ( ) => !host.Controller.State.Operations.IsBusy( OperationSlot.About ) && host.RemappedAfterUnmap( ) );

        Assert.Equal( "About window failed: cannot open display", host.Controller.State.Notices.Text );
    }

    /// <summary>One application owner on a fake compositor, with its bundled companion folder replaced.</summary>
    private sealed class Host : IDisposable
    {
        private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "sm-about-owner-" );

        private readonly ActiveApplication _app;

        private readonly OwnerCompletionQueue<OwnerResult> _queue;

        private readonly Action<OwnerResult> _handle;

        private readonly StandInTool _writer = new( "printf '%s' \"$2\" > \"$0.mime\"\ncat > \"$0.bytes\"\n" );

        internal Host( string companionFolder, string language = UiLanguageNames.English )
        {
            var paths = new AppPaths( _root.FullName, _root.FullName, _root.FullName, _root.FullName );
            var store = new ConfigurationStore( paths );
            Assert.True( store.Save( new( )
            {
                Ui = new( ) { Language = language },
                Overlay = new( ) { PreferredOutput = "TEST" },
                Session = new( ) { Save = false }
            } )
                .Success );

            var type = typeof( ActiveApplication );
            _app = new( LaunchOptions.Parse( ["--daemon", "--active"] ), paths, store, store.Load( ), ApplicationLanguages.Shipped,
                new SharpMarker.Services.Images.ConfiguratorRunner( ).RunAsync, companionFolder, TestDesktopTools.Create( ) );

            var clipboard = new SharpMarker.Services.Clipboard.ClipboardService( TimeProvider.System, writer: _writer.Path );
            typeof( ContentTransfer ).GetField( "_clipboard", Private )!.SetValue( _app.Content, clipboard );
            Controller = ( InteractionController ) type.GetField( "_controller", Private )!.GetValue( _app )!;
            _queue = ( OwnerCompletionQueue<OwnerResult> ) type.GetField( "_completions", Private )!.GetValue( _app )!;
            _handle = new Action<OwnerResult>( _app.Handle );
            Server = new FakeWaylandCompositor( [
                .. FakeWaylandCompositor.OverlayGlobals( ),
                new( 105, "wl_output", 4, new( "TEST", 320, 200, 0, 0, 320,
                    200 ) )
            ] )
            { SurfaceSize = (320, 200) };

            var overlay = new WaylandOverlayRuntime( Controller, _ => { }, _ => null, TimeProvider.System, NullLogger.Instance,
                displayName: Server.SocketPath );

            ShowingInternals.Install( _app.Showing, overlay );
            PumpUntil( ( ) => overlay.HasActivated && Server.Requests.Any( Mapped ) );
        }

        internal InteractionController Controller { get; }

        /// <summary>The stand-in clipboard writer, so no test ever writes the desktop clipboard.</summary>
        internal string ClipboardWriter => _writer.Path;

        internal FakeWaylandCompositor Server { get; }

        internal WaylandOverlayRuntime? Overlay => _app.Showing.Overlay;

        internal int Workers
        {
            get
            {
                var workers = typeof( ActiveApplication ).GetField( "_workers", Private )!.GetValue( _app )!;
                var flights = workers
                    .GetType( )
                    .GetField( "_flights", Private )!.GetValue( workers )!;

                return ( int ) flights
                    .GetType( )
                    .GetProperty( "Count" )!.GetValue( flights )!;
            }
        }

        /// <summary>Runs the catalogue command and hands its effects to the application, as the owner loop does.</summary>
        internal void Open( )
        {
            var launch = Assert.Single( Controller
                .Execute( CommandNames.OpenAbout )
                .Effects.OfType<LaunchAbout>( ) );

            _app.Effects( launch );
        }

        internal void Hide( ) => _app.Showing.Hide( );

        internal void Tray( string command ) => _handle( new TrayRequested( new( command ) ) );

        internal bool RemappedAfterUnmap( )
        {
            var requests = Server.Requests.ToArray( );
            var hidden = Array.IndexOf( requests, Unmapped );

            return hidden >= 0 &&
                   requests
                       .Skip( hidden + 1 )
                       .Any( Mapped );
        }

        internal void PumpUntil( Func<bool> ready )
        {
            var deadline = DateTime.UtcNow + TimeSpan.FromSeconds( 10 );
            while ( !ready( ) && DateTime.UtcNow < deadline )
            {
                Overlay!.Step( _queue, _handle, TimeSpan.Zero );
                Thread.Sleep( 5 );
            }

            Assert.True( ready( ), string.Join( "\n", Server.Requests ) );
        }

        /// <summary>Delivers completions with no overlay, as the hidden daemon's loop does.</summary>
        internal void DrainUntil( Func<bool> ready )
        {
            var deadline = DateTime.UtcNow + TimeSpan.FromSeconds( 10 );
            while ( !ready( ) && DateTime.UtcNow < deadline )
            {
                _queue.Wait( TimeSpan.FromMilliseconds( 20 ) );
                _queue.Drain( _handle );
            }

            Assert.True( ready( ) );
        }

        private static bool Mapped( string request ) => request.StartsWith( "wl_surface.attach ", StringComparison.Ordinal ) && request != Unmapped;

        public void Dispose( )
        {
            _app.Dispose( );
            Server.Dispose( );
            _writer.Dispose( );
            _root.Delete( true );
        }
    }
}
