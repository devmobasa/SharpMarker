using System.Collections.Immutable;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Services.Capture;
using SkiaSharp;

namespace SharpMarker.Desktop.Tests;

/// <summary>
/// Copy text from screen during the tour. The overlay shows the practice drawing, not the drawing kept for after the tour, so the practice
/// drawing's redactions hide what recognition reads: on the Mac, where Apple Vision reads the frozen desktop, and on a display that the
/// preview captures itself, where Tesseract reads it.
/// </summary>
public sealed class TourTextRecognitionTests
{
    private const int Width = 960;

    private const int Height = 640;

    private const int Scale = 2;

    private const int BytesPerPixel = 4;

    private static readonly Point2 RegionStart = new( 100, 250 );

    private static readonly Point2 RegionEnd = new( 400, 450 );

    /// <summary>Where the redaction goes: clear of the toolbar and the tour's card, and inside the region.</summary>
    private static readonly Point2 RedactionStart = new( 130, 300 );

    private static readonly Point2 RedactionEnd = new( 200, 360 );

    /// <summary>The redaction's centre in the region's pixels.</summary>
    private static readonly (int X, int Y) UnderRedaction = (130, 160);

    /// <summary>A pixel of the region clear of the redaction.</summary>
    private static readonly (int X, int Y) ClearOfIt = (500, 340);

    private static readonly PreviewDisplayCaptureTarget Target =
        new( new( 17, "Selected display", new( 0, 0, Width * Scale, Height * Scale ), Scale, Scale ), 55 );

    [AvaloniaFact]
    public async Task OnTheMacVisionReadsNothingAPracticeRedactionHides( )
    {
        var vision = new Vision( );
        using var session = new PreviewSession( new PreviewSessionServices { ScreenCapture = new Screen( ) } )
        {
            CaptureTargetRequested = ( ) => new( 1, Width * Scale, Height * Scale, 0 ),
            TextRecognizer = vision,
            RecognitionTextRequested = ( _, _ ) => Task.CompletedTask
        };

        session.Resize( new( Width, Height ), Scale );
        await RedactDuringTheTourAsync( session );

        using var read = await CopyTextAsync( session, vision.Read );

        Assert.NotNull( session.Controller.DrawingBeforeTour );
        Assert.NotEqual( SKColors.Blue, read.GetPixel( UnderRedaction.X, UnderRedaction.Y ) );
        Assert.Equal( SKColors.Blue, read.GetPixel( ClearOfIt.X, ClearOfIt.Y ) );
    }

    [AvaloniaFact]
    public async Task OnACapturedDisplayTesseractReadsNothingAPracticeRedactionHides( )
    {
        var tesseract = new Tesseract( );
        using var session = new PreviewSession( new PreviewSessionServices { DisplayCapture = new Display( ), DisplayTextRecognizer = tesseract } )
        {
            DisplayCaptureTargetRequested = ( ) => Target,
            ExcludeDisplayCaptureWindowsRequested = ( ) => new Lease( ),
            DisplayRegionVisibleRequested = ( ) => true,
            DisplayRegionAlignmentRequested = _ => true,
            RecognitionTextRequested = ( _, _ ) => Task.CompletedTask
        };

        session.Resize( new( Width, Height ), Scale );
        await RedactDuringTheTourAsync( session );

        using var read = await CopyTextAsync( session, tesseract.Read );

        Assert.NotNull( session.Controller.DrawingBeforeTour );
        Assert.NotEqual( SKColors.Blue, read.GetPixel( UnderRedaction.X, UnderRedaction.Y ) );
        Assert.Equal( SKColors.Blue, read.GetPixel( ClearOfIt.X, ClearOfIt.Y ) );
    }

    /// <summary>Starts the tour, turns its practice board to the live desktop and draws a secure redaction there.</summary>
    private static async Task RedactDuringTheTourAsync( PreviewSession session )
    {
        session.Execute( CommandNames.ReplayTour );
        session.Execute( CommandNames.ReturnToTransparent );
        session.Execute( CommandNames.EnterRedactionMode );
        session.Execute( CommandNames.RedactionSecure );

        Drag( session, RedactionStart, RedactionEnd );
        await session.CaptureWork;
    }

    /// <summary>Copies the text of the region from the screen, and decodes the picture that the recognizer was handed.</summary>
    private static async Task<SKBitmap> CopyTextAsync( PreviewSession session, TaskCompletionSource<byte[]> read )
    {
        session.Execute( CommandNames.CopyTextFromScreen );
        await session.CaptureWork;
        Drag( session, RegionStart, RegionEnd );

        var png = await read.Task.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );
        await session.RecognitionWork;

        return SKBitmap.Decode( png );
    }

    private static void Drag( PreviewSession session, Point2 from, Point2 to )
    {
        session.Handle( new PointerButton( session.Now, from, MouseButton.Left, true, Modifiers.None ) );
        session.Handle( new PointerMoved( session.Now, to, PointerButtons.Left, Modifiers.None ) );
        session.Handle( new PointerButton( session.Now, to, MouseButton.Left, false, Modifiers.None ) );
    }

    /// <summary>A blue desktop, which the redaction must hide where it lies.</summary>
    private static RasterPixels Blue( int width, int height )
    {
        var pixels = new byte[width * height * BytesPerPixel];
        for ( var offset = 0; offset < pixels.Length; offset += BytesPerPixel )
        {
            pixels[offset] = byte.MaxValue;
            pixels[offset + 3] = byte.MaxValue;
        }

        return new( width, height, pixels );
    }

    /// <summary>Hands Apple Vision's input to the test and reads nothing in it.</summary>
    private sealed class Vision : IPreviewTextRecognizer
    {
        internal TaskCompletionSource<byte[]> Read { get; } = new( TaskCreationOptions.RunContinuationsAsynchronously );

        public Task<PreviewTextRecognitionResult> RecognizeAsync( ImmutableArray<byte> png, string languages, CancellationToken stop )
        {
            Read.SetResult( png.ToArray( ) );

            return Task.FromResult( new PreviewTextRecognitionResult( "" ) );
        }
    }

    /// <summary>Hands Tesseract's input to the test and reads nothing in it.</summary>
    private sealed class Tesseract : IPreviewDisplayTextRecognizer
    {
        internal TaskCompletionSource<byte[]> Read { get; } = new( TaskCreationOptions.RunContinuationsAsynchronously );

        public bool HasLanguages( string languages ) => true;

        public Task<ScreenTextRead> RecognizePngAsync( ReadOnlyMemory<byte> png, string languages, CancellationToken stop )
        {
            Read.SetResult( png.ToArray( ) );

            return Task.FromResult( new ScreenTextRead( "" ) );
        }
    }

    /// <summary>The Mac's screen capture with access granted, whose freeze is the blue desktop; nothing else is asked of it.</summary>
    private sealed class Screen : IPreviewScreenCapture
    {
        public bool HasAccess => true;

        public string AccessSettingsTarget => "";

        public bool AuthorizeBackgroundCapture( ) => true;

        public void RememberActiveWindow( )
        {
        }

        public PreviewDesktopSnapshot? ReadDesktop( ) => null;

        public IPreviewDesktopCapture? CreateDesktop( PreviewCaptureTarget target, Size2 viewport, PreviewDesktopSnapshot? desktop ) => null;

        public Task<OperationCompletion<OperationMessage>> RunAreaAsync( PreviewCaptureTarget target, CaptureScreen request, PreviewCaptureJob job,
            PreviewCaptureAssets assets, CancellationToken stop ) => throw new NotSupportedException( );

        public Task<PreviewCaptureResult> CaptureBackgroundAsync( PreviewCaptureTarget target, CancellationToken stop ) =>
            Task.FromResult( new PreviewCaptureResult( Blue( target.PixelWidth, target.PixelHeight ) ) );

        public Task<OperationCompletion<Rgba>> SampleAsync( PreviewCaptureTarget target, PreviewSampleLocation location, TimeProvider time,
            CancellationToken stop ) => throw new NotSupportedException( );

        public Task<OperationCompletion<OperationMessage>> DeliverAsync( byte[] bytes, string sink, CaptureConfig config, CaptureName name,
            CancellationToken stop, bool drawings = false ) => throw new NotSupportedException( );
    }

    /// <summary>A display whose every frame is the blue desktop.</summary>
    private sealed class Display : IPreviewDisplayCapture
    {
        public bool IsAvailable => true;

        public Task<PreviewDisplayCaptureResult> CaptureAsync( PreviewDisplayCaptureTarget target, CancellationToken stop ) =>
            Task.FromResult<PreviewDisplayCaptureResult>( new( new( target, TimeSpan.FromSeconds( 1 ), Blue( Width * Scale, Height * Scale ) ) ) );
    }

    private sealed class Lease : IDisposable
    {
        public void Dispose( )
        {
        }
    }
}
