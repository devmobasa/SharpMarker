using SharpMarker.Config;
using SharpMarker.Diagnostics;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Platform.Mac;
using SkiaSharp;

namespace SharpMarker.App.Mac;

internal sealed partial class PreviewSmokeScenario
{
    private PreviewSmokeScreen? _screen;

    private async Task RunScreen( )
    {
        _screen ??= PreviewSmokeScreen.Create( );
        if ( !_screen.HasAccess( ) )
        {
            Passed = false;
            foreach ( var step in MacSmokeProtocol.PhaseSteps( MacSmokeProtocol.Screen ) )
            {
                _report( new( step, MacSmokeProtocol.Fail,
                    "Screen Recording access is absent. Grant it outside smoke, then run again; no permission was requested." ) );
            }

            return;
        }

        await Step( MacSmokeProtocol.Capture, CaptureScreen );
        await Step( MacSmokeProtocol.Text, RecognizeScreen );
        await Step( MacSmokeProtocol.Colour, SampleScreen );
        await Step( MacSmokeProtocol.Recording, RecordScreen );
    }

    private async Task<MacSmokeEvent> CaptureScreen( )
    {
        var display = _screen!.ReadTarget( );
        var capture = new PreviewScreenCapture( new( _screen ), new PreviewMemoryClipboard( ), _screen );
        // The native adapter is diagnostic-only; the engine still owns admission and completion.
        using var screenSession = CreateScreenSession( capture );
        ConfigureScreenSession( screenSession, display );
        screenSession.Execute( CommandNames.CaptureFileFull );
        await screenSession.CaptureWork;
        RequireScreenActivity( screenSession, OperationSlot.Capture );
        using var png = SKBitmap.Decode( Artifact( ScreenPng ) );
        Require( png is not null && png.Width == display.PixelWidth && png.Height == display.PixelHeight, "Screenshot device pixels differ." );

        return new( MacSmokeProtocol.Capture, MacSmokeProtocol.Pass, "Authorized selected-display screenshot decoded; no permission request.",
            [ScreenPng], display.PixelWidth, display.PixelHeight );
    }

    private async Task<MacSmokeEvent> RecognizeScreen( )
    {
        var capture = new PreviewScreenCapture( new( _screen! ), new PreviewMemoryClipboard( ), _screen );
        using var session = CreateScreenSession( capture );
        ConfigureScreenSession( session, _screen!.ReadTarget( ) );
        session.RecognitionTextRequested = ( _, _ ) => Task.CompletedTask;
        session.Execute( CommandNames.CopyTextFromScreen );
        await session.CaptureWork;
        RequireScreenActivity( session, OperationSlot.ZoomFreeze );
        DragScreenRegion( session );
        await session.RecognitionWork;
        RequireScreenActivity( session, OperationSlot.TextRecognition );

        return Success( MacSmokeProtocol.Text, "Authorized desktop region passed through Vision; text stayed in memory, outside logs and system clipboard." );
    }

    private async Task<MacSmokeEvent> SampleScreen( )
    {
        var capture = new PreviewScreenCapture( new( _screen! ), new PreviewMemoryClipboard( ), _screen );
        using var session = CreateScreenSession( capture );
        ConfigureScreenSession( session, _screen!.ReadTarget( ) );
        session.Execute( CommandNames.PickScreenColor );
        session.Handle( new PointerButton( session.Now, new( SampleX, SampleY ), MouseButton.Left, true, Modifiers.None ) );
        session.Handle( new PointerButton( session.Now, new( SampleX, SampleY ), MouseButton.Left, false, Modifiers.None ) );
        var deadline = DateTime.UtcNow.AddSeconds( MacSmokeProtocol.TimeoutSeconds );
        while ( session.Controller.State.Operations.IsBusy( OperationSlot.ColorSample ) )
        {
            Require( DateTime.UtcNow < deadline, "Colour sample timed out." );
            await Task.Delay( PollMilliseconds );
        }

        RequireScreenActivity( session, OperationSlot.ColorSample );

        return Success( MacSmokeProtocol.Colour, "Authorized displayed pixel sampled through the engine's colour picker." );
    }

    private async Task<MacSmokeEvent> RecordScreen( )
    {
        var capture = new PreviewScreenCapture( new( _screen! ), new PreviewMemoryClipboard( ), _screen );
        using var session = CreateScreenSession( capture );
        ConfigureScreenSession( session, _screen!.ReadTarget( ) );
        try
        {
            session.Execute( CommandNames.RecordScreen );
            session.Handle( new KeyEvent( session.Now, KeyCode.Enter, "", true, false, Modifiers.None ) );
            await session.RecordingWork;
            RequireScreenActivity( session, OperationSlot.RecordingStart );
            await Task.Delay( TimeSpan.FromSeconds( RecordingSeconds ) );
            session.Execute( CommandNames.RecordScreen );
            await session.RecordingWork;
            RequireScreenActivity( session, OperationSlot.RecordingFinish );
            var path = Artifact( ScreenVideo );
            Require( File.Exists( path ) && new FileInfo( path ).Length > 0, "Screen recording was not published." );

            return Success( MacSmokeProtocol.Recording, "Authorized recording reached first frame, stopped and remuxed to MP4.", ScreenVideo );
        }
        finally
        {
            await session.ShutdownRecordingAsync( );
        }
    }

    private PreviewSession CreateScreenSession( PreviewScreenCapture capture )
    {
        var services = new PreviewSessionServices
        {
            Time = _time,
            Launcher = new PreviewLauncher( ( _, _ ) => Task.CompletedTask ),
            ScreenCapture = capture,
            ScreenRecording = new PreviewScreenRecording( Path.Combine( _options.Profile, RecordingFiles.Directory ), _screen! )
        };

        return new( services )
        {
            TextRecognizer = _recognizer ?? new PreviewVisionTextRecognizer( new MacVisionTextRecognizer( ) )
        };
    }

    private void ConfigureScreenSession( PreviewSession session, MacCaptureTarget target )
    {
        var config = session.Preferences.Authored;
        var capture = config.Capture with
        {
            ScreenshotDirectory = _options.Output,
            FilenameTemplate = ScreenBasename,
            PdfFilenameTemplate = ScreenBasename,
            CopyToClipboard = false,
            IncludeDrawings = false,
            ExitAfterCapture = false
        };
        session.ApplyPreferences( session.Preferences with { Authored = config with { Capture = capture } } );
        session.Resize( new( PreviewSizes.Width, PreviewSizes.Height ), 1 );
        session.CaptureTargetRequested = ( ) => target.ToPreview( );
        session.RecordingDisplayRequested = ( _, _ ) => Task.FromResult<PreviewCaptureTarget?>( target.ToPreview( ) );
    }

    private static void DragScreenRegion( PreviewSession session )
    {
        var start = new Point2( RegionInset, RegionInset );
        var end = new Point2( PreviewSizes.Width - RegionInset, PreviewSizes.Height - RegionInset );
        session.Handle( new PointerButton( session.Now, start, MouseButton.Left, true, Modifiers.None ) );
        session.Handle( new PointerMoved( session.Now, end, PointerButtons.Left, Modifiers.None ) );
        session.Handle( new PointerButton( session.Now, end, MouseButton.Left, false, Modifiers.None ) );
    }

    private static void RequireScreenActivity( PreviewSession session, OperationSlot slot )
    {
        var entry = LatestActivity( session, slot );
        Require( entry.State == ActivityState.Done && entry.Name is not null, "Screen operation failed: " + slot + ". " + entry.Reason );
    }

    private const string ScreenBasename = "screen";

    private const string ScreenPng = "screen.png";

    private const string ScreenVideo = "screen.mp4";

    private const int RecordingSeconds = 2;

    private const float RegionInset = 20;

    private const float SampleX = 400;

    private const float SampleY = 300;
}
