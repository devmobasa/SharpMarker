using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.DesktopPreview;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.WindowsProof.Tests;

/// <summary>
/// The capture commands whose shared code uses the preview's own capture types reach their Windows result through the proof's panel and
/// session. The proof's display capture refuses the ones it cannot serve, and a screenshot goes to it rather than to the shared screen
/// capture, which Windows does not have. Neither result is the macOS notice.
/// </summary>
public sealed class ProofCaptureTests
{
    private const string DirectCaptureUnavailable = "Direct capture is unavailable";

    [AvaloniaTheory]
    [Trait( "Category", "Windows" )]
    [InlineData( CommandNames.PickScreenColor )]
    [InlineData( CommandNames.RecordScreen )]
    [InlineData( CommandNames.ToggleFreeze )]
    [InlineData( CommandNames.CopyAnnotatedScreenPng )]
    public void TheProofRefusesTheEyedropperRecordingFreezeAndAnnotatedScreenAsUnavailable( string command )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        using var proof = new ProofHost( "wayscriber-proof-capture" );

        proof.Session.Execute( command );

        var notices = proof.Session.Controller.State.Notices.Text;
        Assert.False( proof.Session.Controller.State.Operations.IsBusy( OperationSlot.Capture ) );
        Assert.Contains( DirectCaptureUnavailable, notices, StringComparison.Ordinal );
        Assert.DoesNotContain( "macOS", notices, StringComparison.Ordinal );
    }

    [AvaloniaFact]
    [Trait( "Category", "Windows" )]
    public async Task AScreenshotGoesToTheProofsDisplayCaptureNotToTheSharedScreenCapture( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        using var proof = new ProofHost( "wayscriber-proof-screenshot" );
        var session = proof.Session;
        var capture = session.Preferences.Authored.Capture with { ScreenshotDirectory = proof.Folder };
        session.ApplyPreferences( session.Preferences with { Authored = session.Preferences.Authored with { Capture = capture } } );
        var unavailable = PreviewCaptureNotice.Unavailable.Format( session.Controller.UiText );

        session.Execute( CommandNames.CaptureFileFull );
        await session.CaptureWork;

        var notices = session.Controller.State.Notices.Text;
        Assert.Null( session.ScreenCapture );
        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.Capture ) );
        Assert.DoesNotContain( unavailable, notices, StringComparison.Ordinal );
        Assert.DoesNotContain( "macOS", notices, StringComparison.Ordinal );
    }
}
