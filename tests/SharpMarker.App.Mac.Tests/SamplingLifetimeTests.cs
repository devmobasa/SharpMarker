using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Platform.Mac;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.App.Mac.Tests;

public sealed class SamplingLifetimeTests
{
    [Fact]
    public async Task SamplingNeverChangesTheExclusionPolicyOfTheFollowingCleanScreenshot( )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend( );
        var service = new PreviewScreenCapture( new( backend ), new ExportTestClipboard( ) );
        using var sample = await service.SampleAsync( ScreenCaptureTests.PreviewTarget, new( new( 200, 150 ), new( 400, 300 ) ),
            new ReadinessTestTime( ), CancellationToken.None );
        Assert.True( backend.Target!.IncludeApplication );

        using var screenshot = await service.RunAsync( ScreenCaptureTests.PreviewTarget, "clipboard", files.Config, new( "Page" ), CancellationToken.None );

        Assert.False( backend.Target.IncludeApplication );
        Assert.Equal( ScreenCaptureTests.Target, backend.Target );
        Assert.Null( sample.Failure );
        Assert.Null( screenshot.Failure );
    }

    [AvaloniaFact]
    public async Task DirectReadTimeoutFallsBackWithoutWaitingForTheNativeCallback( )
    {
        using var files = new ExportTestDirectory( );
        var time = new ReadinessTestTime( );
        var backend = new FakeMacCaptureBackend { Pending = new( TaskCreationOptions.RunContinuationsAsynchronously ) };
        using var session = ScreenCaptureTests.Session( backend, files, time: time );
        session.Resize( new( 400, 300 ), 2 );
        session.Target!.Erase( new SKColor( 21, 43, 65 ) );
        ScreenSamplingTests.Pick( session, new( 200, 150 ) );
        var work = session.CaptureWork;

        time.Advance( SampleTimeoutMilliseconds );
        await work.WaitAsync( TimeSpan.FromSeconds( TestTimeoutSeconds ) );

        Assert.Equal( new Rgba( 21, 43, 65 ), ScreenSamplingTests.Colour( session ) );
        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.ColorSample ) );
        Assert.Equal( 0, time.ActiveTimers );
        backend.Pending.SetResult( ScreenSamplingTests.Grid( ) );
        EditingTestHost.Pump( );
        Assert.Equal( new Rgba( 21, 43, 65 ), ScreenSamplingTests.Colour( session ) );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task DisplayReadOrPermissionCallbacksCannotSampleIntoAReplacementController( bool permission )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend { Granted = !permission, GrantOnRequest = true };
        using var session = ScreenCaptureTests.Session( backend, files );
        var before = ScreenSamplingTests.Colour( session );
        void Replace( )
        {
            session.Restore( session.Snapshot );
            session.Controller.State.Operations.Admit( OperationSlot.ColorSample, UiText.English.Operations );
        }

        if ( permission )
        {
            backend.Requesting = Replace;
        }
        else
        {
            session.CaptureTargetRequested = ( ) =>
            {
                Replace( );

                return ScreenCaptureTests.PreviewTarget;
            };
        }

        ScreenSamplingTests.Pick( session, new( 200, 150 ) );
        await session.CaptureWork;

        Assert.Equal( before, ScreenSamplingTests.Colour( session ) );
        Assert.True( session.Controller.State.Operations.IsBusy( OperationSlot.ColorSample ) );
        Assert.Equal( 0, backend.Captures );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task SamplingValidatesOnlyTheSelectedDisplayAroundAcquisition( bool selectedChanged )
    {
        using var files = new ExportTestDirectory( );
        var clipboard = new ExportTestClipboard( );
        var catalog = new AreaCaptureCatalog( );
        var selected = AreaCaptureCatalog.Main with { Bounds = new( -400, -300, 400, 300 ) };
        catalog.Snapshot = catalog.Snapshot with { Displays = [selected, AreaCaptureCatalog.Other] };
        var backend = new FakeMacCaptureBackend { Result = ScreenSamplingTests.Grid( ) };
        backend.Capturing = ( ) => catalog.Snapshot = catalog.Snapshot with
        {
            Displays = selectedChanged ? [selected with { Rotation = 90 }, AreaCaptureCatalog.Other] : [selected]
        };
        using var session = new PreviewSession( new PreviewSessionServices
        {
            Time = new ReadinessTestTime( ),
            ImageClipboard = clipboard,
            ScreenCapture = new PreviewScreenCapture( new( backend ), clipboard, catalog )
        } );
        session.CaptureTargetRequested = ( ) => ScreenCaptureTests.PreviewTarget;
        session.ApplyPreferences( session.Preferences with { Authored = session.Preferences.Authored with { Capture = files.Config } } );
        session.Resize( new( 400, 300 ), 2 );
        var before = ScreenSamplingTests.Colour( session );

        ScreenSamplingTests.Pick( session, new( 200, 150 ) );
        await session.CaptureWork;

        Assert.Equal( selectedChanged ? before : new Rgba( 4, 3, 91 ), ScreenSamplingTests.Colour( session ) );
        Assert.Equal( selected, backend.Target!.ExpectedDisplay );
        Assert.True( backend.Target.IncludeApplication );
        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.ColorSample ) );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task ActualComposedBoardOrFrozenZoomSuppliesOpaqueFallbackWithoutDesktopAccess( bool frozen )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend( );
        using var session = ScreenCaptureTests.Session( backend, files );
        if ( frozen )
        {
            session.Resize( new( 400, 300 ), 1 );
            session.Execute( CommandNames.ZoomIn );
            await session.CaptureWork;
        }
        else
        {
            var snapshot = session.Snapshot;
            session.Restore( snapshot.WithPageOnSolidBoard( snapshot.Document.Active, new( 21, 43, 65 ) ) );
        }

        backend.Granted = false;
        using var canvas = new PreviewCanvas( session, composition: new ImmediateComposition( ) );
        var window = new Window { Width = 400, Height = 300, Content = canvas };
        try
        {
            window.Show( );
            canvas.Resume( );
            EditingTestHost.Pump( );
            var point = new Point2( 200, 150 );
            var expected = frozen ? new Rgba( 255, 0, 0 ) : new Rgba( 21, 43, 65 );
            var document = session.Snapshot.Document;
            var histories = session.Snapshot.Histories;

            ScreenSamplingTests.Pick( session, point );
            await session.CaptureWork;

            Assert.Equal( expected, ScreenSamplingTests.Colour( session ) );
            Assert.False( session.CapturePermissionDenied );
            Assert.Same( document, session.Snapshot.Document );
            Assert.Same( histories, session.Snapshot.Histories );
            Assert.Equal( frozen ? 1 : 0, backend.Captures );
        }
        finally
        {
            canvas.Pause( );
            window.Close( );
        }
    }

    private const int SampleTimeoutMilliseconds = 1100;

    private const int TestTimeoutSeconds = 5;
}
