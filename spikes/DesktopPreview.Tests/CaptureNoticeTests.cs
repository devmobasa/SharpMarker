using SharpMarker.Config;
using SharpMarker.Platform.Mac;

namespace SharpMarker.DesktopPreview.Tests;

/// <summary>The preview's own capture notice, which shared code gives in place of the Mac backend's failure.</summary>
public sealed class CaptureNoticeTests
{
    /// <summary>The notice names the macOS version the capture backend requires, not a copy that could drift.</summary>
    [Fact]
    public void TheUnavailableNoticeNamesTheBackendsMinimumMacVersion( ) =>
        Assert.Equal( MacCaptureSupport.MinimumMacMajorVersion, PreviewCaptureNotice.MinimumMacMajorVersion );

    /// <summary>On Windows a capture this build cannot make names the Windows build; it once asked for a newer macOS.</summary>
    [Fact]
    [Trait( "Category", "Windows" )]
    public void OnWindowsTheUnavailableNoticeNamesTheWindowsBuild( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        var text = PreviewCaptureNotice.Unavailable.Format( UiText.English );

        Assert.Equal( $"Screen capture is not available yet in {BuildInfo.ProductName} for Windows.", text );
    }
}
