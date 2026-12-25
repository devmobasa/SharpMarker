using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Services.Capture;
using SkiaSharp;

namespace SharpMarker.Desktop.Tests;

public sealed class DisplayRegionCaptureTests
{
    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task RegionUsesOneVerifiedFrameAndExactFractionalDpiCrop( bool review )
    {
        using var files = new ExportTestDirectory( );
        var clipboard = new ExportTestClipboard( );
        var source = new FrameSource( );
        var (session, lease) = Create( files, clipboard, source, review );
        using ( session )
        {
            session.Execute( review ? CommandNames.CaptureRegionInteractive : CommandNames.CaptureClipboardRegion );
            await session.CaptureWork;
            Assert.True( session.Controller.State.Viewport.Frozen?.Verified );
            Assert.True( lease.Released );

            PreviewTestSteps.ChooseRegion( session );
            await session.CaptureWork;
            if ( review )
            {
                session.Handle( new KeyEvent( session.Now, KeyCode.C, "c", true, false, Modifiers.Ctrl ) );
                await session.CaptureWork;
            }

            Assert.Equal( 1, source.Reads );
            Assert.Null( session.Controller.State.Viewport.Frozen );
            using var image = SKBitmap.Decode( clipboard.Bytes );
            Assert.NotNull( image );
            Assert.Equal( 300, image.Width );
            Assert.Equal( 225, image.Height );
            Assert.Equal( SKColors.Blue, image.GetPixel( 0, 0 ) );
        }
    }

    [AvaloniaFact]
    public async Task WrongOverlayBoundsPreventAcquisition( )
    {
        using var files = new ExportTestDirectory( );
        var clipboard = new ExportTestClipboard( );
        var source = new FrameSource( );
        var (session, _) = Create( files, clipboard, source, review: false );
        using ( session )
        {
            session.DisplayRegionAlignmentRequested = _ => false;
            session.Execute( CommandNames.CaptureClipboardRegion );
            await session.CaptureWork;

            Assert.Equal( 0, source.Reads );
            Assert.Null( session.Controller.State.Viewport.Frozen );
            Assert.Null( clipboard.Bytes );
        }
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task ChangedSelectedDisplayDiscardsARegionBeforeReviewOrDelivery( bool review )
    {
        using var files = new ExportTestDirectory( );
        var clipboard = new ExportTestClipboard( );
        var (session, _) = Create( files, clipboard, new( ), review );
        using ( session )
        {
            session.Execute( review ? CommandNames.CaptureRegionInteractive : CommandNames.CaptureClipboardRegion );
            await session.CaptureWork;
            Assert.NotNull( session.Controller.State.Viewport.Frozen );

            session.DisplayCaptureTargetRequested = ( ) => Target with { Revision = Target.Revision + 1 };
            PreviewTestSteps.ChooseRegion( session );
            await session.CaptureWork;
            if ( review )
            {
                session.Handle( new KeyEvent( session.Now, KeyCode.C, "c", true, false, Modifiers.Ctrl ) );
            }

            Assert.Null( clipboard.Bytes );
            Assert.Null( session.Controller.State.Viewport.Frozen );
        }
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task TextRecognitionUsesTheFrozenCropAndIgnoresLateOutputAfterDisplayChange( bool changed )
    {
        using var files = new ExportTestDirectory( );
        var pending = new TaskCompletionSource<ScreenTextRead>( TaskCreationOptions.RunContinuationsAsynchronously );
        var recognizer = new TextRecognizer( pending.Task );
        var source = new FrameSource( );
        var (session, _) = Create( files, new( ), source, review: false, recognizer );
        using ( session )
        {
            var copied = "previous clipboard";
            session.RecognitionTextRequested = ( text, _ ) =>
            {
                copied = text;

                return Task.CompletedTask;
            };

            session.Execute( CommandNames.CopyTextFromScreen );
            await session.CaptureWork;
            PreviewTestSteps.ChooseRegion( session );

            var crop = await recognizer.Crop.Task.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );
            using var decoded = SKBitmap.Decode( crop );
            Assert.Equal( 300, decoded.Width );
            Assert.Equal( 225, decoded.Height );
            Assert.Equal( SKColors.Blue, decoded.GetPixel( 0, 0 ) );
            if ( changed )
            {
                session.DisplayCaptureTargetRequested = ( ) => Target with { Revision = Target.Revision + 1 };
            }

            pending.SetResult( new ScreenTextRead( "Synthetic result" ) );
            await session.RecognitionWork;

            Assert.Equal( 1, source.Reads );
            Assert.Equal( changed ? "previous clipboard" : "Synthetic result", copied );
        }
    }

    [AvaloniaFact]
    public void MissingLanguageMakesTheCommandUnavailableBeforeCapture( )
    {
        using var files = new ExportTestDirectory( );
        var source = new FrameSource( );
        var recognizer = new TextRecognizer( Task.FromResult( new ScreenTextRead( "Unused" ) ) ) { Available = false };
        var (session, _) = Create( files, new( ), source, review: false, recognizer );
        using ( session )
        {
            session.Execute( CommandNames.CopyTextFromScreen );

            Assert.Equal( 0, source.Reads );
            Assert.Contains( "language data is missing", session.Controller.State.Notices.Text, StringComparison.OrdinalIgnoreCase );
            Assert.Null( session.Controller.State.Viewport.Frozen );
        }
    }

    private static (PreviewSession Session, TestLease Lease) Create( ExportTestDirectory files, ExportTestClipboard clipboard, FrameSource source,
        bool review, TextRecognizer? recognizer = null )
    {
        var lease = new TestLease( );
        var session = new PreviewSession( new PreviewSessionServices
        {
            ImageClipboard = clipboard,
            DisplayCapture = source,
            DisplayTextRecognizer = recognizer
        } )
        {
            DisplayCaptureTargetRequested = ( ) => Target,
            ExcludeDisplayCaptureWindowsRequested = ( ) => lease,
            DisplayRegionVisibleRequested = ( ) => true,
            DisplayRegionAlignmentRequested = _ => true
        };
        session.Resize( new( NativeWidth / Scale, NativeHeight / Scale ), Scale );
        PreviewTestSteps.ConfigureRegionCapture( session, files, review );

        return (session, lease);
    }

    private const int NativeWidth = 601;

    private const int NativeHeight = 451;

    private const float Scale = 1.5f;

    private static readonly PreviewDisplayCaptureTarget Target =
        new( new( 17, "Selected display", new( -NativeWidth, -50, NativeWidth, NativeHeight ), Scale, Scale ), 55 );

    private sealed class TestLease : IDisposable
    {
        internal bool Released { get; private set; }

        public void Dispose( ) => Released = true;
    }

    private sealed class TextRecognizer( Task<ScreenTextRead> result ) : IPreviewDisplayTextRecognizer
    {
        internal bool Available { get; init; } = true;

        internal TaskCompletionSource<byte[]> Crop { get; } = new( TaskCreationOptions.RunContinuationsAsynchronously );

        public bool HasLanguages( string languages ) => Available;

        public Task<ScreenTextRead> RecognizePngAsync( ReadOnlyMemory<byte> png, string languages, CancellationToken stop )
        {
            Crop.SetResult( png.ToArray( ) );

            return result;
        }
    }

    private sealed class FrameSource : IPreviewDisplayCapture
    {
        public bool IsAvailable => true;

        internal int Reads { get; private set; }

        public Task<PreviewDisplayCaptureResult> CaptureAsync( PreviewDisplayCaptureTarget target, CancellationToken stop )
        {
            Reads++;
            var pixels = new byte[NativeWidth * NativeHeight * 4];
            for ( var y = 0; y < NativeHeight; y++ )
            {
                for ( var x = 0; x < NativeWidth; x++ )
                {
                    var offset = (y * NativeWidth + x) * 4;
                    pixels[offset + (x < 150 ? 2 : 0)] = byte.MaxValue;
                    pixels[offset + 3] = byte.MaxValue;
                }
            }

            return Task.FromResult<PreviewDisplayCaptureResult>( new( new( target, TimeSpan.FromSeconds( 1 ), new( NativeWidth, NativeHeight, pixels ) ) ) );
        }
    }
}
