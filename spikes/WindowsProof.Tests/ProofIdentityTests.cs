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

        using var proof = new ProofHost( "wayscriber-proof-identity" );

        proof.Session.Execute( CommandNames.CheckUpdates );

        Assert.Equal( $"{BuildInfo.ProductName} — controls", proof.Panel.Title );
        Assert.StartsWith( PreviewBuild.Identity, proof.Panel.DescribeWindowsPreviewReport( ), StringComparison.Ordinal );
        Assert.Contains( $"{BuildInfo.ProductName} for Windows", proof.Session.Notice, StringComparison.Ordinal );
    }
}
