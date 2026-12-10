using SharpMarker.Platform.Mac;

namespace SharpMarker.DesktopPreview.Tests;

/// <summary>The preview's capture notice against the Mac capture backend it stands in for.</summary>
public sealed class CaptureNoticeBackendTests
{
    /// <summary>The notice names the macOS version the capture backend requires, not a copy that could drift.</summary>
    [Fact]
    public void TheUnavailableNoticeNamesTheBackendsMinimumMacVersion( ) =>
        Assert.Equal( MacCaptureSupport.MinimumMacMajorVersion, PreviewCaptureNotice.MinimumMacMajorVersion );
}
