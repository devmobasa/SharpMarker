using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Platform.Mac;

namespace SharpMarker.App.Mac.Tests;

public sealed class WindowCatalogTests
{
    [AvaloniaTheory]
    [InlineData( "none" )]
    [InlineData( "hide" )]
    [InlineData( "dispose" )]
    public async Task EngineInitiatedDrawRemembersTheTargetAndHonorsRetirementDuringTheRead( string retire )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var files = new ExportTestDirectory( );
        var clipboard = new ExportTestClipboard( );
        var backend = new AreaCaptureBackend( );
        var catalog = new AreaCaptureCatalog( );
        catalog.Snapshot = catalog.Snapshot with { FrontmostProcessId = Environment.ProcessId, Windows = [] };
        using var session = CaptureAreaTests.Session( files, clipboard, backend, catalog );
        var composition = new DeferredComposition( );
        var displays = new FakeDisplays( );
        using var panel = new PreviewPanel( new PreviewPanelOptions( Windowed: false ) { SettingsPath = directory.File( "settings.json" ) }, ( ) => { },
            session, new PreviewPanelServices { Displays = displays, Composition = composition, Time = new ReadinessTestTime( ) } );

        try
        {
            panel.Show( );
            panel.ToggleDrawing( );
            CompleteShowing( composition );
            Assert.True( panel.IsDrawing );
            panel.PassThrough( );

            var selected = AreaCaptureCatalog.External;
            catalog.Snapshot = catalog.Snapshot with { FrontmostProcessId = selected.ProcessId, Windows = [selected] };
            var reads = 0;
            catalog.Reading = ( ) =>
            {
                reads++;
                if ( retire == "hide" )
                {
                    panel.HideOverlay( );
                }
                else if ( retire == "dispose" )
                {
                    panel.Dispose( );
                }
            };
            session.Execute( CommandNames.PassthroughDrawToggle );
            CompleteShowing( composition );

            Assert.Equal( retire == "none", panel.IsDrawing );
            Assert.Equal( retire == "none", displays.HasInput );
            Assert.True( reads > 0 );

            if ( retire == "none" )
            {
                catalog.Reading = null;
                await AssertRememberedWindowCaptured( session, catalog, backend, clipboard );
            }
        }
        finally
        {
            panel.Dispose( );
            panel.Close( );
        }
    }

    [Fact]
    public void ListingClipsNegativeDesktopCoordinatesPreservesZOrderAndRejectsUnusableWindows( )
    {
        var display = new PreviewCaptureDisplay( 9, new( -400, -300, 400, 300 ), 800, 600 );
        PreviewCaptureWindow[] excluded =
        [
            new( 10, Environment.ProcessId, 0, 1, new( -400, -300, 400, 300 ) ),
            new( 11, 4242, 20, 1, new( -400, -300, 400, 300 ) ),
            new( 12, 4242, 0, 0, new( -400, -300, 400, 300 ) ),
            new( 13, 4242, 0, 1, new( double.NaN, 0, 200, 100 ) ),
            new( 14, 4242, 0, 1, new( -400, -300, 0, 100 ) ),
            new( 15, 4242, 0, 1, new( 200, 100, 200, 100 ) )
        ];
        var first = new PreviewCaptureWindow( 22, 4242, 0, 1, new( -500, -350, 300, 200 ) );
        var second = new PreviewCaptureWindow( 23, 4243, 0, 1, new( -200, -150, 100, 100 ) );
        var desktop = new PreviewDesktopSnapshot( [display], [.. excluded, first, second], 4242 );
        var windows = PreviewCaptureLayout.PickerWindows( desktop, display, new( 800, 600 ) );

        Assert.Equal( 2, windows.Length );
        Assert.Equal( new Rect2( 0, 0, 400, 300 ), windows[0].Bounds );
        Assert.Equal( new Size2( 300, 200 ), windows[0].LogicalSize );
        Assert.Equal( new Rect2( 400, 300, 600, 500 ), windows[1].Bounds );
    }

    [AvaloniaTheory]
    [InlineData( "picker" )]
    [InlineData( "replace" )]
    [InlineData( "dispose" )]
    public async Task LateListingCannotPopulateAnotherPickerOrController( string transition )
    {
        using var files = new ExportTestDirectory( );
        using var catalog = new DelayedWindowCatalog( );
        var clipboard = new ExportTestClipboard( );
        using var session = new PreviewSession( new PreviewSessionServices
        {
            Time = new ReadinessTestTime( ),
            ImageClipboard = clipboard,
            ScreenCapture = new PreviewScreenCapture( new( new FakeMacCaptureBackend( ) ), clipboard, catalog )
        } );
        session.CaptureTargetRequested = ( ) => ScreenCaptureTests.PreviewTarget;
        session.Resize( new( 400, 300 ), 2 );
        PreviewTestSteps.ConfigureRegionCapture( session, files, review: false );
        session.Execute( CommandNames.CaptureClipboardRegion );
        var oldListing = session.WindowWork;
        await catalog.Started.Task.WaitAsync( TimeSpan.FromSeconds( ListingTimeoutSeconds ) );
        if ( transition == "dispose" )
        {
            session.Dispose( );
        }
        else
        {
            if ( transition == "replace" )
            {
                session.Restore( session.Snapshot );
            }
            else
            {
                session.Handle( new KeyEvent( session.Now, KeyCode.Escape, "", true, false, Modifiers.None ) );
            }

            session.Execute( CommandNames.CaptureClipboardRegion );
            await session.WindowWork;
            await session.CaptureWork;
        }

        catalog.Release.Set( );
        await oldListing;
        if ( transition != "dispose" )
        {
            session.Handle( new PointerMoved( session.Now, new( 250, 175 ), PointerButtons.None, Modifiers.None ) );
            var visual = Assert.Single( session.Controller.Build( ).Select( node => node.Payload ).OfType<ScreenRegionVisual>( ) );
            Assert.Equal( new Rect2( 200, 150, 300, 250 ), visual.Region );
        }
    }

    private static async Task AssertRememberedWindowCaptured( PreviewSession session, AreaCaptureCatalog catalog, AreaCaptureBackend backend,
        ExportTestClipboard clipboard )
    {
        var selected = AreaCaptureCatalog.External;
        var other = selected with { Id = OtherWindowId, Bounds = AreaCaptureCatalog.Other.Bounds };
        catalog.Snapshot = catalog.Snapshot with { FrontmostProcessId = Environment.ProcessId, Windows = [other, selected] };
        session.CaptureTargetRequested = ( ) => ScreenCaptureTests.PreviewTarget;

        session.Execute( CommandNames.CaptureActiveWindow );
        await session.CaptureWork;

        Assert.NotNull( clipboard.Bytes );
        Assert.Equal( AreaCaptureCatalog.Main.Id, Assert.Single( backend.Reads ) );
    }

    private sealed class DelayedWindowCatalog : IMacCaptureCatalog, IDisposable
    {
        internal TaskCompletionSource Started { get; } = new( TaskCreationOptions.RunContinuationsAsynchronously );

        internal ManualResetEventSlim Release { get; } = new( );

        private int _reads;

        public MacDesktopSnapshot Read( )
        {
            var first = Interlocked.Increment( ref _reads ) == 1;
            var window = AreaCaptureCatalog.External;
            if ( first )
            {
                Started.TrySetResult( );
                if ( !Release.Wait( TimeSpan.FromSeconds( ListingTimeoutSeconds ) ) )
                {
                    throw new TimeoutException( "The listing test did not release its worker." );
                }
            }
            else
            {
                window = window with { Bounds = new( 200, 150, 100, 100 ) };
            }

            return new( [AreaCaptureCatalog.Main], [window], window.ProcessId );
        }

        public void Dispose( ) => Release.Dispose( );
    }

    private static void CompleteShowing( DeferredComposition composition )
    {
        EditingTestHost.Pump( );
        Assert.NotEmpty( composition.Pending );
        while ( composition.Pending.TryDequeue( out var frame ) )
        {
            frame.SetResult( );
            EditingTestHost.Pump( );
        }
    }

    private const int ListingTimeoutSeconds = 10;

    private const uint OtherWindowId = 23;
}
