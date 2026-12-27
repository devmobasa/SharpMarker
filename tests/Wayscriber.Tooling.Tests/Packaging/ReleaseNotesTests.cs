using Wayscriber.Tooling;

namespace Wayscriber.Tooling.Tests;

/// <summary>The draft's notes name each platform's download and say plainly which downloads are unsigned and what that asks of users.</summary>
public sealed class ReleaseNotesTests
{
    [Fact]
    public void ASignedReleaseNamesEachDownloadAndHowToCheckIt( )
    {
        using var folder = new Workspace( );
        ReleaseSumsTests.WriteRelease( folder, notarized: true );

        var notes = ReleaseNotes.Render( PackagingFixtures.Wayscriber, PackagingFixtures.Version, folder.Root, windowsSigned: true );

        Assert.Contains( "| Debian, Ubuntu and their derivatives, x86-64 | `wayscriber_1.2.3-1_amd64.deb` |\n", notes );
        Assert.Contains( "| Fedora, RHEL and their derivatives, x86-64 | `wayscriber-1.2.3-1.x86_64.rpm` |\n", notes );
        Assert.Contains( "| Windows 11, x64 | `wayscriber-v1.2.3-windows-x64-setup.exe` (installer) or `wayscriber-v1.2.3-windows-x64.zip` (portable), " +
                         "app binaries and setup installer signed with Authenticode (Inno Setup's `unins000.exe` is not separately signed) |\n", notes );
        Assert.Contains( "| macOS 26 or later on Apple silicon | `Wayscriber-v1.2.3-macos-arm64.zip`, signed with a Developer ID and notarized; " +
                         "or `brew install --cask devmobasa/tap/wayscriber` |\n", notes );
        Assert.Contains( "[Installation](https://github.com/devmobasa/wayscriber#installation)", notes );
        Assert.Contains( "sha256sum --check --ignore-missing SHA256SUMS", notes );
        Assert.Contains( "Get-FileHash wayscriber-v1.2.3-windows-x64-setup.exe", notes );
        Assert.DoesNotContain( "Unsigned", notes );
    }

    [Fact]
    public void AnUnsignedReleaseSaysSoForEachPlatformAndHowToOpenIt( )
    {
        using var folder = new Workspace( );
        ReleaseSumsTests.WriteRelease( folder, notarized: false );

        var notes = ReleaseNotes.Render( PackagingFixtures.Wayscriber, PackagingFixtures.Version, folder.Root, windowsSigned: false );

        Assert.Contains( "| Windows 11, x64 | `wayscriber-v1.2.3-windows-x64-setup.exe` (installer) or `wayscriber-v1.2.3-windows-x64.zip` (portable), " +
                         "**not signed** |\n", notes );
        Assert.Contains( "`Wayscriber-v1.2.3-macos-arm64-unsigned.zip`, **not signed with a Developer ID or notarized**", notes );
        Assert.Contains( "### Unsigned downloads", notes );
        Assert.Contains( "choose **Open Anyway** in System Settings › Privacy & Security", notes );
        Assert.Contains( "If macOS reports that the app is damaged", notes );
        Assert.Contains( "Move `Wayscriber.app` to `/Applications`", notes );
        Assert.Contains( "xattr -dr com.apple.quarantine /Applications/Wayscriber.app", notes );
        Assert.Contains( "tccutil reset ScreenCapture cs.wayscriber.mac", notes );
        Assert.Contains( "SmartScreen", notes );
    }
}
