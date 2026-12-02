using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.DesktopPreview;

namespace SharpMarker.WindowsProof.Tests;

/// <summary>
/// The Windows proof's panel and session, composed with the proof's own displays and clipboard, name the app and the Windows build from
/// the shared preview code, which no longer reaches the Mac entry point for them.
/// </summary>
public sealed class ProofIdentityTests
{
    [AvaloniaFact]
    [Trait( "Category", "Windows" )]
    public void TheProofsPanelAndSessionNameTheAppAndTheWindowsBuild( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "This test exercises Windows behaviour." );

        var folder = Directory.CreateTempSubdirectory( "wayscriber-proof-identity" );
        using var clipboard = WindowsClipboard.Start( );
        PreviewPanel? panel = null;
        using var session = new PreviewSession( imageClipboard: new WindowsImageClipboard( ( ) => panel?.Clipboard ), shapeClipboard: clipboard,
            displayCapture: new WindowsDisplayCapture( ) );

        using var displays = new WindowsDisplays( ( ) => panel, ProofPassthrough.Window, ( ) => session.Target, ( ) => session.Controller.PassingThrough,
            _ => { } );

        panel = new PreviewPanel( true, ( ) => { }, session, settingsPath: Path.Combine( folder.FullName, "settings.json" ), displays: displays,
            clipboard: clipboard, profileAvailable: false );

        try
        {
            session.Execute( CommandNames.CheckUpdates );

            Assert.Equal( $"{BuildInfo.ProductName} — controls", panel.Title );
            Assert.StartsWith( PreviewBuild.Identity, panel.DescribeWindowsPreviewReport( ), StringComparison.Ordinal );
            Assert.Contains( $"{BuildInfo.ProductName} for Windows", session.Notice, StringComparison.Ordinal );
        }
        finally
        {
            panel.Dispose( );
            panel.Close( );
            folder.Delete( recursive: true );
        }
    }
}
