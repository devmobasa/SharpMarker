using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class FrozenDesktopLifetimeTests
{
    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task DenialRetiresFreezeAndRedactionUsesTheSharedSecureFallback( bool redaction )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend { Granted = false };
        using var session = ScreenCaptureTests.Session( backend, files );
        var permissionNotices = new List<bool>( );
        session.HostNoticeChanged += _ => permissionNotices.Add( session.CapturePermissionDenied );

        session.Resize( FrozenDesktopTests.CanvasSize, 1 );
        Start( session, redaction );
        await session.CaptureWork;

        Assert.True( session.CapturePermissionDenied );
        Assert.Equal( 0, backend.Requests );
        Assert.Contains( "System Settings", session.Notice, StringComparison.Ordinal );
        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.ZoomFreeze ) );
        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.RedactionFreeze ) );
        Assert.Null( session.Controller.State.Viewport.Frozen );
        Assert.Empty( session.ImageAssets );
        if ( redaction )
        {
            Assert.Equal( RedactionMode.Secure, Assert.IsType<RedactionShape>( Assert.Single( session.Snapshot.Document.Active.Shapes ) ).Mode );
        }

        backend.Granted = true;
        session.RetryScreenCapture( );
        await session.CaptureWork;
        Assert.False( session.CapturePermissionDenied );
        Assert.NotNull( session.Controller.State.Viewport.Frozen );
        Assert.Equal( new[] { true, false }, permissionNotices );
        Assert.DoesNotContain( "denied", session.Notice, StringComparison.OrdinalIgnoreCase );
        Assert.Empty( Directory.GetFiles( files.Path ) );
    }

    [AvaloniaFact]
    public async Task RetryAuthorizesBeforeAdmittingTheShortFreezeDeadline( )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend { Granted = false, GrantOnRequest = true };
        using var session = ScreenCaptureTests.Session( backend, files );
        backend.Requesting = ( ) => Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.ZoomFreeze ) );
        session.Execute( CommandNames.ToggleFreeze );
        await session.CaptureWork;
        Assert.True( session.CapturePermissionDenied );
        Assert.Equal( 0, backend.Requests );
        Assert.Equal( 0, backend.Captures );

        session.RetryScreenCapture( );
        await session.CaptureWork;
        Assert.NotNull( session.Controller.State.Viewport.Frozen );
        Assert.False( session.CapturePermissionDenied );
        Assert.Equal( 1, backend.Requests );
        Assert.Equal( 1, backend.Captures );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task DisposedRetryCannotRequestPermissionOrCaptureAgain( bool disposeDuringAuthorization )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend { Granted = false, GrantOnRequest = true };
        using var session = ScreenCaptureTests.Session( backend, files );
        session.Execute( CommandNames.ToggleFreeze );
        await session.CaptureWork;

        if ( disposeDuringAuthorization )
        {
            backend.Requesting = session.Dispose;
        }
        else
        {
            session.Dispose( );
        }

        session.RetryScreenCapture( );

        Assert.Equal( disposeDuringAuthorization ? 1 : 0, backend.Requests );
        Assert.Equal( 0, backend.Captures );
    }

    [AvaloniaTheory]
    [InlineData( "hide" )]
    [InlineData( "escape" )]
    [InlineData( "resize" )]
    [InlineData( "replace" )]
    [InlineData( "dispose" )]
    [InlineData( "deadline" )]
    public async Task RetiredFreezeCannotInstallLatePixelsOrRetainTimers( string transition )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend { Pending = new( TaskCreationOptions.RunContinuationsAsynchronously ) };
        var time = new ReadinessTestTime( );
        using var session = ScreenCaptureTests.Session( backend, files, time: time );
        session.Resize( FrozenDesktopTests.CanvasSize, 1 );
        session.Execute( CommandNames.ToggleFreeze );
        var work = session.CaptureWork;
        Assert.Equal( 1, backend.Captures );

        Retire( session, time, transition );
        backend.Pending.SetResult( FakeMacCaptureBackend.Pixels( ) );
        await work;
        Assert.Null( session.Controller.State.Viewport.Frozen );
        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.ZoomFreeze ) );
        Assert.Equal( 0, time.ActiveTimers );
        Assert.Empty( session.ImageAssets );
        Assert.Empty( Directory.GetFiles( files.Path ) );
    }

    [AvaloniaTheory]
    [InlineData( "hide" )]
    [InlineData( "resize" )]
    [InlineData( "replace" )]
    public async Task InstalledFreezeIsRetiredWithItsComposerImage( string transition )
    {
        using var files = new ExportTestDirectory( );
        var time = new ReadinessTestTime( );
        using var session = ScreenCaptureTests.Session( new( ), files, time: time );
        session.Resize( FrozenDesktopTests.CanvasSize, 1 );
        session.Execute( CommandNames.ToggleFreeze );
        await session.CaptureWork;
        var frozen = session.Controller.State.Viewport.Frozen;
        Assert.NotNull( frozen );
        session.Render( );
        Assert.True( session.HoldsImage( frozen.Asset ) );

        Retire( session, time, transition );
        Assert.False( session.HoldsImage( frozen.Asset ) );
        Assert.Null( session.Controller.State.Viewport.Frozen );
    }

    [AvaloniaFact]
    public async Task WrongDisplayFailsWithoutInstallingPixels( )
    {
        using var files = new ExportTestDirectory( );
        var wrong = FakeMacCaptureBackend.Pixels( ).Frame! with { DisplayId = 99 };
        var backend = new FakeMacCaptureBackend { Result = new( wrong ) };
        using var session = ScreenCaptureTests.Session( backend, files );
        session.Execute( CommandNames.ToggleFreeze );
        await session.CaptureWork;

        Assert.Equal( 1, backend.Captures );
        Assert.Null( session.Controller.State.Viewport.Frozen );
        Assert.Contains( "display", session.Notice, StringComparison.OrdinalIgnoreCase );
    }

    [AvaloniaFact]
    public async Task DisplayReadReplacementCannotCaptureForTheReplacementController( )
    {
        using var files = new ExportTestDirectory( );
        var backend = new FakeMacCaptureBackend( );
        using var session = ScreenCaptureTests.Session( backend, files );
        session.CaptureTargetRequested = ( ) =>
        {
            session.Restore( session.Snapshot );
            session.Controller.State.Operations.Admit( OperationSlot.ZoomFreeze, UiText.English.Operations );

            return ScreenCaptureTests.PreviewTarget;
        };
        session.Execute( CommandNames.ToggleFreeze );
        await session.CaptureWork;

        Assert.True( session.Controller.State.Operations.IsBusy( OperationSlot.ZoomFreeze ) );
        Assert.Equal( 0, backend.Captures );
    }

    private static void Start( PreviewSession session, bool redaction )
    {
        if ( redaction )
        {
            FrozenDesktopTests.DrawRedaction( session );
        }
        else
        {
            session.Execute( CommandNames.ToggleFreeze );
        }
    }

    private static void Retire( PreviewSession session, ReadinessTestTime time, string transition )
    {
        switch ( transition )
        {
            case "hide":
                session.Suspend( );

                break;
            case "escape":
                session.Handle( new KeyEvent( session.Now, KeyCode.Escape, "", true, false, Modifiers.None ) );

                break;
            case "resize":
                session.Resize( new( 640, 480 ), 1 );

                break;
            case "replace":
                session.Restore( session.Snapshot );

                break;
            case "dispose":
                session.Dispose( );

                break;
            case "deadline":
                time.Advance( ExpiredFreezeMilliseconds );
                EditingTestHost.Pump( );

                break;
            default:
                throw new ArgumentException( "Unknown test transition.", nameof( transition ) );
        }
    }

    private const int ExpiredFreezeMilliseconds = 31000;
}
