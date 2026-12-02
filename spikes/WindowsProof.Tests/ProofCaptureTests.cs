using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.DesktopPreview;
using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.WindowsProof.Tests;

/// <summary>
/// The capture commands whose shared code uses the preview's own capture types reach their Windows result through the proof's panel and
/// session. The proof's display capture refuses the ones it cannot serve, and a screenshot goes to it rather than to the shared screen
/// capture, which Windows does not have. Neither result is the macOS notice.
/// </summary>
public sealed class ProofCaptureTests
{
    [AvaloniaTheory]
    [Trait( "Category", "Windows" )]
    [InlineData( CommandNames.PickScreenColor )]
    [InlineData( CommandNames.RecordScreen )]
    [InlineData( CommandNames.ToggleFreeze )]
    [InlineData( CommandNames.CopyAnnotatedScreenPng )]
    [InlineData( CommandNames.CaptureActiveWindow )]
    [InlineData( CommandNames.CaptureAllMonitors )]
    public void TheProofRefusesWhatItsDisplayCaptureCannotServeAsUnavailable( string command )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        using var proof = new ProofHost( "wayscriber-proof-capture" );
        var session = proof.Session;
        var unavailable = session.Controller.UiText.Workers.Messages[WorkerNoticeId.DirectCaptureUnavailable];

        session.Execute( command );

        var notices = session.Controller.State.Notices.Text;
        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.Capture ) );
        Assert.Contains( unavailable, notices, StringComparison.Ordinal );
        Assert.DoesNotContain( "macOS", notices, StringComparison.Ordinal );
    }

    /// <summary>
    /// A region screenshot needs the drawing overlay shown full screen on its display, where the proof's display capture can align the
    /// region; the shared window picker, which lists windows through the screen capture, never runs.
    /// </summary>
    [AvaloniaFact]
    [Trait( "Category", "Windows" )]
    public void TheProofAsksForTheFullDrawingOverlayBeforeARegionScreenshot( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        using var proof = new ProofHost( "wayscriber-proof-region" );
        var session = proof.Session;
        var alignment = session.Controller.UiText.Workers.Messages[WorkerNoticeId.CaptureRegionAlignmentRequired];

        session.Execute( CommandNames.CaptureClipboardRegion );

        var notices = session.Controller.State.Notices.Text;
        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.Capture ) );
        Assert.Null( session.Controller.State.Viewport.Frozen );
        Assert.Empty( RegionVisuals( session ) );
        Assert.Contains( alignment, notices, StringComparison.Ordinal );
        Assert.DoesNotContain( "macOS", notices, StringComparison.Ordinal );
    }

    /// <summary>
    /// The panel is never opened, so it has chosen no display. Where Windows offers display capture, the proof's display capture path
    /// answers that the display is gone; where it does not, the command is refused as unavailable. The shared screen capture never runs.
    /// </summary>
    [AvaloniaFact]
    [Trait( "Category", "Windows" )]
    public async Task AScreenshotGoesToTheProofsDisplayCaptureWhichNeedsAChosenDisplay( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        using var proof = new ProofHost( "wayscriber-proof-screenshot" );
        var session = proof.Session;
        var capture = session.Preferences.Authored.Capture with { ScreenshotDirectory = proof.Folder };
        session.ApplyPreferences( session.Preferences with { Authored = session.Preferences.Authored with { Capture = capture } } );
        var expected = ExpectedScreenshotNotice( session );

        session.Execute( CommandNames.CaptureFileFull );
        await session.CaptureWork;

        var notices = session.Controller.State.Notices.Text;
        Assert.Null( session.ScreenCapture );
        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.Capture ) );
        Assert.Contains( expected, notices, StringComparison.Ordinal );
        Assert.DoesNotContain( "macOS", notices, StringComparison.Ordinal );
        Assert.Empty( Directory.GetFiles( proof.Folder, "*.png" ) );
    }

    /// <summary>
    /// Text capture goes to the proof's display text recognition, which needs its engine, the engine's language data and the full drawing
    /// overlay. The session's own recognizer, which Windows does not have, never runs.
    /// </summary>
    [AvaloniaFact]
    [Trait( "Category", "Windows" )]
    public void TextCaptureGoesToTheProofsDisplayTextRecognition( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        using var proof = new ProofHost( "wayscriber-proof-text" );
        var session = proof.Session;
        var expected = ExpectedTextNotice( session );

        session.Execute( CommandNames.CopyTextFromScreen );

        var notices = session.Controller.State.Notices.Text;
        Assert.Null( session.TextRecognizer );
        Assert.Contains( expected, notices, StringComparison.Ordinal );
        Assert.DoesNotContain( "Apple Vision", notices, StringComparison.Ordinal );
    }

    private static ScreenRegionVisual[] RegionVisuals( PreviewSession session ) => session.Controller
        .Build( )
        .Select( node => node.Payload )
        .OfType<ScreenRegionVisual>( )
        .ToArray( );

    private static string ExpectedTextNotice( PreviewSession session )
    {
        var messages = session.Controller.UiText.Workers.Messages;
        if ( session.DisplayTextRecognizer is not { } engine )
        {
            return messages[WorkerNoticeId.RecognitionEngineMissing];
        }

        if ( !engine.HasLanguages( session.Controller.State.Config.Capture.OcrLanguages ) )
        {
            return messages[WorkerNoticeId.RecognitionLanguageDataUnavailable];
        }

        return messages[WorkerNoticeId.CaptureRegionAlignmentRequired];
    }

    private static string ExpectedScreenshotNotice( PreviewSession session )
    {
        var messages = session.Controller.UiText.Workers.Messages;
        if ( session.HasDisplayCapture )
        {
            return messages[WorkerNoticeId.CaptureDisplayChanged];
        }

        return messages[WorkerNoticeId.DirectCaptureUnavailable];
    }
}
