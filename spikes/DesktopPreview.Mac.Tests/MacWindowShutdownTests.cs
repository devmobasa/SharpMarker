namespace SharpMarker.DesktopPreview.Tests;

/// <summary>AppKit's quit Apple Event decides whether a quit is the system shutting down.</summary>
public sealed class MacWindowShutdownTests
{
    [Fact]
    public void WithoutAQuitAppleEventThereIsNoSystemShutdown( ) => Assert.False( MacWindow.IsSystemShutdown( ) );
}
