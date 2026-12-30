using System.Reflection;
using Microsoft.Extensions.Logging.Abstractions;
using SkiaSharp;
using Wayscriber.App;
using Wayscriber.Config;
using Wayscriber.Domain;
using Wayscriber.Platform.Wayland;
using Wayscriber.Services.Capture;
using Wayscriber.TestSupport;

namespace Wayscriber.App.Tests;

[Collection( "Native overlay" )]
public sealed partial class FreezeAcquisitionTests
{
    private static readonly TimeSpan PurposeReadingTime = TimeSpan.FromSeconds( 2 );

    private static readonly TimeSpan RemapReplacementWait = TimeSpan.FromMilliseconds( 500 );

    private sealed class FreezeFixture : IDisposable
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;

        private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "sm-freeze-frame-" );

        private readonly TimeProvider _time;

        private readonly ActiveApplication _app;

        private readonly FakeWaylandCompositor _server;

        private readonly OwnerCompletionQueue<OwnerResult> _queue;

        private readonly Action<OwnerResult> _handle;

        private readonly Action _afterStep;

        internal InteractionController Controller { get; }

        internal WaylandOverlayRuntime Overlay { get; }

        internal string RootPath => _root.FullName;

        /// <param name="wired">The runtime hands its effects to the application, so input sent through the fake reaches it as a user's would.</param>
        /// <param name="openFrozen">The overlay opens as <c>--toggle --frozen</c> opens it: the explicit freeze starts before the first paint.</param>
        /// <param name="mode">The <c>--mode</c> the application starts with, applied at its first activation.</param>
        /// <param name="unseen">Runs once the overlay has committed its first frame and before any frame shows it.</param>
        /// <param name="failedFrozenShow">
        /// The application shows the overlay itself, as its daemon does, after a <c>--toggle --frozen</c> showing that failed to connect.
        /// </param>
        /// <param name="ext">How the fake answers ext-image-copy-capture; by default each frame of the 800x600 output is ready.</param>
        /// <param name="frameCallbacks">
        /// False runs without frame callbacks: the overlay does not pace frames by them, as with UseFrameCallbacks off, and the fake answers
        /// none until a test turns them on.
        /// </param>
        internal FreezeFixture( CaptureConfig? capture = null, bool direct = false, bool wired = false, bool openFrozen = false, string? mode = null,
            Action<FreezeFixture>? unseen = null, bool failedFrozenShow = false, FakeCapture? ext = null, bool frameCallbacks = true,
            FakeGlobal[]? globals = null, string? outputName = null, FakeOutput? output = null, WaylandRuntimeOptions? options = null,
            TimeProvider? time = null )
        {
            _time = time ?? TimeProvider.System;
            try
            {
                var paths = new AppPaths( _root.FullName, _root.FullName, _root.FullName, _root.FullName );

                // A profile toured before, so the tour card never covers the pixels these tests read.
                Assert.True( new OnboardingStore( paths.Onboarding ).Save( OnboardingDocument.Seen )
                    .Success );

                var store = new ConfigurationStore( paths );
                var configuration = new AppConfig
                {
                    Capture = capture ?? new( ),
                    Overlay = new( ) { PreferredOutput = "TEST" },
                    Session = new( ) { Save = false }
                };

                Assert.True( store.Save( configuration ).Success );

                string[] arguments = mode is null ? ["--daemon", "--active"] : ["--daemon", "--active", "--mode", mode];
                _app = TestApplication.Create( LaunchOptions.Parse( arguments ), paths, store, store.Load( ), time: _time );

                Controller = _app.Controller;
                _queue = _app.Completions;
                _handle = new Action<OwnerResult>( _app.Handle );
                _afterStep = _app.AfterOwnerStep;
                FakeGlobal[] capturing = direct
                    ?
                    [
                        new( 106, "ext_image_copy_capture_manager_v1", 1 ),
                    new( 107, "ext_output_image_capture_source_manager_v1", 1 )
                    ]
                    : [];

                var primaryOutput = output ?? new FakeOutput( "TEST", 800, 600, 0, 0, 800, 600 );
                _server = new( [
                    .. FakeWaylandCompositor.OverlayGlobals( ),
                new( 105, "wl_output", 4, primaryOutput ),
                .. capturing,
                .. globals ?? []
                ] )
                { SurfaceSize = (primaryOutput.LogicalWidth, primaryOutput.LogicalHeight), Ext = ext ?? new( Width: 800, Height: 600 ) };

                _server.SendFrameCallbacks = frameCallbacks;
                Func<AssetId, ReadOnlyMemory<byte>?> readAsset = _app.Capture.ReadRenderAsset;

                // As the daemon wires it: backgrounds draw from the pixels the decode coordinator holds, and are pending until it has them.
                var decodes = _app.Content.Decodes;
                if ( failedFrozenShow )
                {
                    Overlay = ShowThroughApplication( );
                }
                else
                {
                    var effects = wired ? new Action<Effect>( _app.Effects ) : _ => { };

                    var runtimeOptions = (options ?? new( )) with { FrameCallbacks = frameCallbacks };
                    Overlay = new( Controller, effects, readAsset, _time, NullLogger.Instance, runtimeOptions,
                        outputName: outputName, displayName: _server.SocketPath, decodedAssets: decodes.ReadPixels, backgroundPending: decodes.IsPending,
                        pixelsConsumed: decodes.PixelsConsumed );

                    ShowingInternals.Install( _app.Showing, Overlay );
                    if ( openFrozen )
                    {
                        ShowingInternals.Invoke( _app.Showing, "ScheduleOpening", true );
                    }
                }

                if ( unseen is not null )
                {
                    PumpUntil( ( ) => _server.Requests.Contains( "wl_surface.commit" ) );
                    unseen( this );
                }

                PumpUntil( ( ) => Overlay.HasActivated && FirstShown is not null && (!openFrozen || Controller.State.Viewport.Frozen is not null) );
            }
            catch
            {
                Dispose( );

                throw;
            }
        }

        /// <summary>
        /// Shows the overlay as the daemon does, through the application, after a <c>--toggle --frozen</c> showing that could not connect;
        /// the daemon keeps running hidden after that failure.
        /// </summary>
        private WaylandOverlayRuntime ShowThroughApplication( )
        {
            using var socket = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
            var pending = ( PendingShowing ) ShowingInternals.Field( _app.Showing, "_pending" )!;
            ShowingInternals.Field( _app.Showing, "_pending", pending with { Frozen = true } );
            using ( NativeEnvironmentVariable.Set( "WAYLAND_DISPLAY", Path.Join( _root.FullName, "missing-display" ) ) )
            {
                ShowingInternals.Invoke( _app.Showing, "TryShowOverlay" );
                Assert.Null( _app.Showing.Overlay );
            }

            using ( NativeEnvironmentVariable.Set( "WAYLAND_DISPLAY", _server.SocketPath ) )
            {
                ShowingInternals.Invoke( _app.Showing, "ShowOverlay" );
            }

            return _app.Showing.Overlay!;
        }

        /// <summary>The probe pixel of the first frame that showed the overlay: the frozen desktop's black, or clear when it showed live.</summary>
        internal Rgba? FirstShown { get; private set; }

        /// <summary>A frame committed before the first one shown held anything: every capture frame must be clear everywhere.</summary>
        internal bool MarkedBeforeShown { get; private set; }

        /// <summary>A pixel every size the tests configure shows, clear of the toolbar and the status line.</summary>
        internal static Point2 Probe => new( 40, 150 );

        internal IReadOnlyList<string> Requests => _server.Requests;

        internal FakeWaylandCompositor Server => _server;

        /// <summary>Closes the overlay as shutdown does: the application lets go of it first, then the runtime is disposed.</summary>
        internal void CloseForShutdown( )
        {
            ShowingInternals.Install( _app.Showing, null );
            Overlay.Dispose( );
        }

        /// <summary>Delivers what the fake has posted, as the client's next sync would: the fake sends posted events in its sync reply.</summary>
        internal void Sync( ) => typeof( WaylandOverlayRuntime ).GetMethod( "Roundtrip", Flags )!.Invoke( Overlay, [] );

        /// <summary>Hands a screenshot request to the application, as its effect handler does.</summary>
        internal void Screenshot( CaptureScreen request ) => Assert.True( _app.Capture.TryHandle( request ) );

        /// <summary>Runs an effect through the application's own handler.</summary>
        internal void Effect( Effect effect ) => _app.Effects( effect );

        internal void Ask( RemoteAsked question )
        {
            Controller.DirectCapture = true;
            ShowingInternals.Move( _app.Showing, new ShowingState.Open( Overlay, true ) );
            _app.Handle( question );
        }

        /// <summary>Hands a sample request to the application, as its effect handler does.</summary>
        internal void Sample( SampleScreen request ) => Assert.True( _app.Capture.TryHandle( request ) );

        internal CaptureBackground Request( string source )
        {
            if ( source != "redaction" )
            {
                return Assert.Single( Controller
                    .Execute( source == "freeze" ? "toggle_freeze" : "zoom_in" )
                    .Effects.OfType<CaptureBackground>( ) );
            }

            Controller.Execute( CommandNames.EnterRedactionMode );
            Controller.Execute( CommandNames.RedactionPixelate );
            var now = _time.GetTimestamp( );
            Controller.Handle( new PointerButton( now, new( 200, 300 ), MouseButton.Left, true, Modifiers.None ) );
            Controller.Handle( new PointerMoved( now, new( 300, 380 ), PointerButtons.Left, Modifiers.None ) );

            return Assert.Single( Controller
                .Handle( new PointerButton( now, new( 300, 380 ), MouseButton.Left, false, Modifiers.None ) )
                .Effects.OfType<CaptureBackground>( ) );
        }

        /// <summary>The application's own freeze result for these pixels, decoded as its worker decodes them.</summary>
        internal OperationCompletion<FrozenCaptured> Frozen( SceneId scene, byte[] png, CancellationToken stop )
        {
            var frozen = typeof( CaptureCoordinator ).GetMethod( "Frozen", Flags )!;

            return ( OperationCompletion<FrozenCaptured> ) frozen.Invoke( _app.Capture, [scene, png, true, stop, false] )!;
        }

        /// <summary>The application's own freeze result for direct capture's raw pixels.</summary>
        internal static FrozenCaptured Raw( SceneId scene, RasterPixels pixels ) => FrozenTiles.Raw( scene, pixels, new( null, true, null, pixels ) );

        /// <summary>The PNG of the frozen desktop the application holds, which exports and text recognition read.</summary>
        internal ReadOnlyMemory<byte>? FrozenPng( ) => Desktop( ).Png( TestContext.Current.CancellationToken );

        /// <summary>The monitors' tiles the frozen desktop hands a worker that renders across a seam, by their assets.</summary>
        internal IEnumerable<AssetId> FrozenTileAssets( ) => Desktop( ).Tiles.Keys;

        /// <summary>The view a region picked on <paramref name="asset"/> is cropped from.</summary>
        internal Viewport RegionSourceView( AssetId asset ) =>
            ( Viewport ) typeof( CaptureCoordinator ).GetMethod( "RegionSourceView", Flags )!.Invoke( _app.Capture, [asset] )!;

        /// <summary>Shows <paramref name="viewport"/>, as a freeze completing does.</summary>
        internal void Show( Viewport viewport ) =>
            typeof( AppState ).GetProperty( nameof( AppState.Viewport ) )!.GetSetMethod( true )!.Invoke( Controller.State, [viewport] );

        private FrozenDesktop Desktop( ) => _app.Capture.FrozenAsset!;

        internal Task<int> OccupyCodec( ManualResetEventSlim entered, ManualResetEventSlim release )
        {
            var codec = _app.Content.Codec;

            return Task.Run( ( ) => codec.Run( TestContext.Current.CancellationToken, ( ) =>
            {
                entered.Set( );
                release.Wait( TestContext.Current.CancellationToken );

                return 1;
            } ), TestContext.Current.CancellationToken );
        }

        internal AcquisitionLifecycle Acquisition( OperationId operation ) => _app.Capture.Acquisition( operation );

        internal void Cancel( string source )
        {
            var outcome = source == "redaction"
                ? Controller.Handle( new KeyEvent( _time.GetTimestamp( ), KeyCode.Escape, "", true, false, Modifiers.None ) )
                : Controller.Execute( source == "freeze" ? "return_to_transparent" : "reset_zoom" );

            var apply = new Action<Effect>( _app.Effects );
            foreach ( var effect in outcome.Effects )
            {
                apply( effect );
            }
        }

        internal void Begin( CaptureBackground request, Func<CancellationToken, Task<OperationCompletion<FrozenCaptured>>> work ) =>
            _app.BeginAcquisition( request, work );

        internal void StartCapture( CaptureBackground request ) => Assert.True( _app.Capture.TryHandle( request ) );

        /// <summary>Pumps until <paramref name="delay"/> is armed on <paramref name="clock"/>, then advances past it.</summary>
        internal void AdvanceTimer( ManualTimeProvider clock, TimeSpan delay )
        {
            PumpUntil( ( ) => clock.ArmedTimers( ).Contains( delay ) );
            clock.Advance( delay );
        }

        /// <summary>
        /// Pumps until the portal notice shows and its reading time runs on <paramref name="clock"/>. The direct reads' budget is as long as the
        /// reading time, so a wait for the timer alone could find that budget; the notice comes only once the direct reads have ended.
        /// </summary>
        internal void PumpUntilPortalNotice( ManualTimeProvider clock )
        {
            var purpose = Controller.UiText.Capture.PortalPurpose;
            PumpUntil( ( ) => Controller.State.Notices.Text == purpose && clock.ArmedTimers( ).Contains( PurposeReadingTime ) );
        }

        internal void PumpUntil( Func<bool> ready )
        {
            var deadline = DateTime.UtcNow + TimeSpan.FromSeconds( 5 );
            while ( !ready( ) && DateTime.UtcNow < deadline )
            {
                Overlay.Step( _queue, _handle, TimeSpan.Zero );
                _afterStep( );
                var shown = Overlay.ShownPixel( Probe );
                MarkedBeforeShown |= FirstShown is null &&
                                     shown is null &&
                                     !( bool ) typeof( WaylandOverlayRuntime ).GetMethod( "CommittedClear", Flags )!.Invoke( Overlay, [] )!;

                FirstShown ??= shown;
                Thread.Sleep( 5 );
            }

            Assert.True( ready( ),
                Controller.State.Notices.Text + " | frozen=" + Controller.State.Viewport.Frozen + " | " + string.Join( "\n", _server.Requests ) );
        }

        public void Dispose( )
        {
            try
            {
                _app?.Dispose( );
            }
            finally
            {
                try
                {
                    _server?.Dispose( );
                }
                finally
                {
                    _root.Delete( true );
                }
            }
        }
    }
}
