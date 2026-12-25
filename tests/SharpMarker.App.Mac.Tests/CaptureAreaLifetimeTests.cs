using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Interaction;
using SharpMarker.Platform.Mac;

namespace SharpMarker.App.Mac.Tests;

public sealed class CaptureAreaLifetimeTests
{
    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task OverlayActivationKeepsTheRememberedExternalWindowAndNeverSubstitutesAClosedTarget( bool closed )
    {
        using var files = new ExportTestDirectory( );
        var clipboard = new ExportTestClipboard( );
        var backend = new AreaCaptureBackend( );
        var catalog = new AreaCaptureCatalog( );
        using var session = CaptureAreaTests.Session( files, clipboard, backend, catalog );
        session.ScreenCapture!.RememberActiveWindow( );
        var other = AreaCaptureCatalog.External with { Id = 23, ProcessId = 4243, Bounds = new( 0, 0, 400, 300 ) };
        catalog.Snapshot = catalog.Snapshot with
        {
            FrontmostProcessId = Environment.ProcessId,
            Windows = closed ? [other] : [other, AreaCaptureCatalog.External]
        };
        session.Execute( CommandNames.CaptureActiveWindow );
        await session.CaptureWork;

        Assert.Equal( !closed, clipboard.Bytes is not null );
        Assert.Equal( closed, backend.Reads.Count == 0 );
        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.Capture ) );
        if ( closed )
        {
            Assert.Empty( Directory.GetFiles( files.Path ) );
        }
    }

    [AvaloniaFact]
    public async Task WindowMovingDuringAcquisitionRejectsTheOldCrop( )
    {
        using var files = new ExportTestDirectory( );
        var clipboard = new ExportTestClipboard( );
        var catalog = new AreaCaptureCatalog( );
        var backend = new AreaCaptureBackend
        {
            Capturing = _ => catalog.Snapshot = catalog.Snapshot with
            {
                Windows = [AreaCaptureCatalog.External with { Bounds = new( 0, 0, 400, 300 ) }]
            }
        };
        using var session = CaptureAreaTests.Session( files, clipboard, backend, catalog );
        session.Execute( CommandNames.CaptureActiveWindow );
        await session.CaptureWork;

        Assert.Null( clipboard.Bytes );
        Assert.Empty( Directory.GetFiles( files.Path ) );
    }

    [AvaloniaFact]
    public async Task FirstGrantCanResolveTheProcessRememberedBeforeOverlayActivation( )
    {
        using var files = new ExportTestDirectory( );
        var clipboard = new ExportTestClipboard( );
        var backend = new FakeMacCaptureBackend { Granted = false, GrantOnRequest = true };
        var catalog = new AreaCaptureCatalog( );
        catalog.Snapshot = catalog.Snapshot with { Windows = [] };
        var service = new PreviewScreenCapture( new( backend ), clipboard, catalog );

        using var session = new PreviewSession( new PreviewSessionServices
        {
            Time = new ReadinessTestTime( ),
            ImageClipboard = clipboard,
            ScreenCapture = service
        } );

        session.CaptureTargetRequested = ( ) => ScreenCaptureTests.PreviewTarget;
        session.Resize( new( 400, 300 ), 2 );
        PreviewTestSteps.ConfigureRegionCapture( session, files, review: false );
        session.ScreenCapture!.RememberActiveWindow( );
        catalog.Snapshot = catalog.Snapshot with { FrontmostProcessId = Environment.ProcessId, Windows = [AreaCaptureCatalog.External] };
        session.Execute( CommandNames.CaptureActiveWindow );
        await session.CaptureWork;

        Assert.Equal( 1, backend.Requests );
        Assert.Equal( 1, backend.Captures );
        Assert.Single( Directory.GetFiles( files.Path ) );
    }

    [AvaloniaTheory]
    [InlineData( "replace" )]
    [InlineData( "dispose" )]
    [InlineData( "cancel" )]
    [InlineData( "deadline" )]
    public async Task RetiredAreaCaptureCannotDeliverLatePixels( string transition )
    {
        using var files = new ExportTestDirectory( );
        var clipboard = new ExportTestClipboard( );
        var pending = new TaskCompletionSource<MacCaptureResult>( TaskCreationOptions.RunContinuationsAsynchronously );
        var started = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var time = new ReadinessTestTime( );
        var backend = new FakeMacCaptureBackend { Pending = pending, Capturing = ( ) => started.TrySetResult( ) };
        var service = new PreviewScreenCapture( new( backend ), clipboard, new AreaCaptureCatalog( ) );
        using var session = new PreviewSession( new PreviewSessionServices { Time = time, ImageClipboard = clipboard, ScreenCapture = service } );
        session.CaptureTargetRequested = ( ) => ScreenCaptureTests.PreviewTarget;
        session.Resize( new( 400, 300 ), 2 );
        PreviewTestSteps.ConfigureRegionCapture( session, files, review: false );
        session.Execute( CommandNames.CaptureAllMonitors );
        var work = session.CaptureWork;
        await started.Task.WaitAsync( TimeSpan.FromSeconds( CaptureStartSeconds ) );
        if ( transition == "replace" )
        {
            session.Restore( session.Snapshot );
        }
        else if ( transition == "dispose" )
        {
            session.Dispose( );
        }
        else if ( transition == "deadline" )
        {
            time.Advance( ExpiredCaptureMilliseconds );
            Avalonia.Threading.Dispatcher.UIThread.RunJobs( );
        }
        else
        {
            session.Controller.State.Operations.Cancel( OperationSlot.Capture );
            session.Apply( Outcome.Consumed );
        }

        pending.SetResult( FakeMacCaptureBackend.Pixels( ) );
        await work;

        Assert.Null( clipboard.Bytes );
        Assert.Empty( Directory.GetFiles( files.Path ) );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task RetiringDuringAnnotatedAuthorizationCannotPublishALatePermissionNotice( bool dispose )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend { Granted = false };
        using var session = ScreenCaptureTests.Session( backend, files );
        backend.Requesting = ( ) =>
        {
            if ( dispose )
            {
                session.Dispose( );
            }
            else
            {
                session.Restore( session.Snapshot );
            }
        };
        var notices = new List<string>( );
        session.HostNoticeChanged += notices.Add;
        session.Execute( CommandNames.CopyAnnotatedScreenPng );
        await session.CaptureWork;

        var trust = MacCapturePermissionText.For( UiLanguageNames.English ).Purpose;
        Assert.Equal( trust, Assert.Single( notices ) );
        Assert.Equal( 0, backend.Captures );
        Assert.False( session.CapturePermissionDenied );
    }

    [AvaloniaFact]
    public async Task OversizedStitchRefusesBeforeReadingOtherDisplays( )
    {
        using var files = new ExportTestDirectory( );
        var clipboard = new ExportTestClipboard( );
        var backend = new AreaCaptureBackend( );
        var catalog = new AreaCaptureCatalog( );
        catalog.Snapshot = catalog.Snapshot with
        {
            Displays = [AreaCaptureCatalog.Main, AreaCaptureCatalog.Other with { Bounds = new( -100000000, -100000000, 200, 200 ) }]
        };
        using var session = CaptureAreaTests.Session( files, clipboard, backend, catalog );
        session.Execute( CommandNames.CaptureAllMonitors );
        await session.CaptureWork;

        Assert.Null( clipboard.Bytes );
        Assert.Equal( new uint[] { 7 }, backend.Reads );
        Assert.Empty( Directory.GetFiles( files.Path ) );
    }

    private const int CaptureStartSeconds = 10;

    private const int ExpiredCaptureMilliseconds = 120000;
}
