using Wayscriber.Config;

namespace Wayscriber.Tooling;

/// <summary>
/// The draft release's notes: the file each platform downloads, whether the Windows and macOS downloads are signed, what an unsigned
/// download asks of its user, and how to check a download against SHA256SUMS. GitHub's list of the release's changes follows them.
/// </summary>
public static class ReleaseNotes
{
    private const string DebianExtension = ".deb";

    private const string RpmExtension = ".rpm";

    private const string ReleasesPath = "/releases";

    /// <summary>The notes of the release whose files are in <paramref name="folder"/>; the Windows job says whether it signed its files.</summary>
    public static string Render( PackageIdentity identity, string version, string folder, bool windowsSigned )
    {
        var listing = ReleaseChecksums.Load( Path.Combine( folder, ReleaseArchive.ChecksumsFile ) );
        var deb = listing.Names.Single( name => name.EndsWith( DebianExtension, StringComparison.Ordinal ) );
        var rpm = listing.Names.Single( name => name.EndsWith( RpmExtension, StringComparison.Ordinal ) );
        var linux = ReleaseArchive.FileName( identity, version, ReleaseArchive.X8664 );
        var windows = ReleaseAssets.WindowsArchive( identity, version );
        var windowsInstaller = ReleaseAssets.WindowsInstaller( identity, version );
        var notarized = File.Exists( Path.Combine( folder, ReleaseAssets.MacArchive( version, notarized: true ) ) );
        var mac = ReleaseAssets.MacArchive( version, notarized );
        var repository = identity.Releases[..^ReleasesPath.Length];
        var windowsState = "**not signed**";
        if ( windowsSigned )
        {
            windowsState = "app binaries and setup installer signed with Authenticode (Inno Setup's `unins000.exe` is not separately signed)";
        }

        var macState = notarized ? "signed with a Developer ID and notarized" : "**not signed with a Developer ID or notarized**";

        return $"""
                ## Downloads

                | Platform | File |
                | --- | --- |
                | Debian, Ubuntu and their derivatives, x86-64 | `{deb}` |
                | Fedora, RHEL and their derivatives, x86-64 | `{rpm}` |
                | Any Linux distribution, x86-64, without an installer | `{linux}` |
                | Windows 11, x64 | `{windowsInstaller}` (installer) or `{windows}` (portable), {windowsState} |
                | macOS 26 or later on Apple silicon | `{mac}`, {macState}; or `{HomebrewCask.InstallCommand( identity )}` |

                Arch Linux installs `{identity.Package}-bin` from the AUR, and Nix this repository's flake. [Installation]({repository}#installation)
                covers every platform.
                {Unsigned( mac, notarized, windowsSigned )}
                ### Checking a download

                `{ReleaseSums.FileName}` lists every file of this release. On Linux, run `sha256sum --check --ignore-missing {ReleaseSums.FileName}`;
                on macOS, `grep 'macos-arm64.*\.zip$' {ReleaseSums.FileName} | shasum -a 256 --check`; on Windows, compare
                `Get-FileHash {windowsInstaller}` (or `{windows}`) in PowerShell with its line in `{ReleaseSums.FileName}`.

                """;
    }

    /// <summary>What an unsigned download asks of its user, or nothing when both are signed.</summary>
    private static string Unsigned( string mac, bool notarized, bool windowsSigned )
    {
        if ( notarized && windowsSigned )
        {
            return "";
        }

        var lines = new List<string> { "", "### Unsigned downloads", "" };
        if ( !notarized )
        {
            lines.Add( $"- **macOS:** `{mac}` is signed ad hoc, not with a Developer ID, and is not notarized, so macOS refuses to open it " +
                       $"at first. Move `{MacBundleNames.App}` to `/Applications`, open it once, then choose **Open Anyway** in System Settings › " +
                       "Privacy & Security. If macOS reports that the app is damaged, clear the quarantine attribute in Terminal with " +
                       $"`xattr -dr com.apple.quarantine /Applications/{MacBundleNames.App}`. After updating an unsigned build, Screen Recording " +
                       $"may still look enabled while pointing at the old build; remove {BuildInfo.ProductName} with the `-` button and add it " +
                       "again in Privacy & Security › Screen & System Audio Recording (or run " +
                       $"`tccutil reset ScreenCapture {MacBundleNames.Identifier}`), then relaunch {BuildInfo.ProductName} and allow Screen Recording again." );
        }

        if ( !windowsSigned )
        {
            lines.Add( "- **Windows:** the executables and libraries are not signed. Microsoft Defender SmartScreen may say that Windows " +
                       "protected your PC; check the download against `SHA256SUMS`, then choose **More info** and **Run anyway**." );
        }

        lines.Add( "" );

        return string.Join( '\n', lines );
    }
}
