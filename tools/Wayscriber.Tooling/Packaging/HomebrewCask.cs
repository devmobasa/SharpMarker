using System.Text.RegularExpressions;
using Wayscriber.Config;

namespace Wayscriber.Tooling;

/// <summary>
/// The Homebrew cask <c>packaging/homebrew/&lt;package&gt;.rb</c>, rendered from the identity, the version and the release's macOS
/// archive checksum. It installs Wayscriber.app from the macOS archive on Apple silicon with macOS 26 or later. Its zap stanza removes only
/// what macOS keeps for the app under its bundle identifier, its preferences, caches, HTTP storage and saved window state, and never the
/// profile folder under Application Support, which holds the user's drawings, named sessions with their images, and settings. The owner's tap,
/// <c>&lt;owner&gt;/homebrew-tap</c>, serves it as <c>Casks/&lt;package&gt;.rb</c>. An archive that is only signed ad hoc gets caveats on
/// opening it past Gatekeeper. Before a release pins it, its checksum is <c>:no_check</c>.
/// </summary>
public sealed record HomebrewCask( PackageIdentity Identity, string Version, string? Sha256, bool Notarized )
{
    public const string Folder = "packaging/homebrew";

    /// <summary>The tap repository's folder of casks.</summary>
    public const string CasksFolder = "Casks";

    private const string Extension = ".rb";

    private const string UnpinnedChecksum = ":no_check";

    /// <summary>Homebrew's description: what the app does, without its name or platform.</summary>
    private const string Description = "Real-time screen annotation tool";

    /// <summary>The oldest macOS the app runs on, macOS 26, as Homebrew names it.</summary>
    private const string MinimumMacOS = ":tahoe";

    private const string Architecture = ":arm64";

    /// <summary>The release version as the cask's url names it, so that a new version changes only the version line.</summary>
    private const string VersionInterpolation = "#{version}";

    private const string TapPrefix = "homebrew-";

    private const RegexOptions LineOptions = RegexOptions.Multiline | RegexOptions.CultureInvariant;

    private static readonly Regex VersionLine = new( "^  version \"([^\"]*)\"$", LineOptions );

    private static readonly Regex ChecksumLine = new( "^  sha256 (?:\"([0-9a-f]{64})\"|:no_check)$", LineOptions );

    public string Name => Identity.Package;

    /// <summary>The cask's file, in this repository's folder and in the tap's.</summary>
    public string FileName => Name + Extension;

    /// <summary>The committed cask of <paramref name="identity"/>, relative to the repository.</summary>
    public static string DefaultPath( PackageIdentity identity ) => $"{Folder}/{identity.Package}{Extension}";

    /// <summary>The tap repository on GitHub: the release page's owner's <c>homebrew-tap</c>.</summary>
    public static string TapRepository( PackageIdentity identity ) => $"{Owner( identity )}/{TapPrefix}tap";

    /// <summary>The command users install the cask with from the owner's tap.</summary>
    public static string InstallCommand( PackageIdentity identity ) => $"brew install --cask {Owner( identity )}/tap/{identity.Package}";

    public static HomebrewCask Unpinned( PackageIdentity identity, string version ) => new( identity, version, null, Notarized: true );

    /// <summary>
    /// The cask of the one macOS archive the release's checksums list, notarized or unsigned; a release with neither, or both, is refused.
    /// </summary>
    public static HomebrewCask Pinned( ReleaseChecksums checksums, PackageIdentity identity, string version )
    {
        var notarized = checksums.Find( ReleaseAssets.MacArchive( version, notarized: true ) );
        var unsigned = checksums.Find( ReleaseAssets.MacArchive( version, notarized: false ) );
        if ( (notarized is null) == (unsigned is null) )
        {
            throw new InvalidDataException( $"The checksums must list one macOS archive, {ReleaseAssets.MacArchive( version, notarized: true )} or " +
                                            $"{ReleaseAssets.MacArchive( version, notarized: false )}." );
        }

        return new HomebrewCask( identity, version, notarized ?? unsigned, notarized is not null );
    }

    /// <summary>
    /// The cask a committed file was rendered from, read back from its version, checksum and archive name, so a committed cask may be
    /// pinned to any published release and still be checked against the identity.
    /// </summary>
    public static HomebrewCask Parse( PackageIdentity identity, string text )
    {
        var versions = VersionLine.Matches( text );
        var checksums = ChecksumLine.Matches( text );
        if ( versions.Count != 1 || checksums.Count != 1 )
        {
            throw new InvalidDataException( "A cask needs exactly one version line and one sha256 line." );
        }

        var version = PackageIdentity.RequireVersion( versions[0].Groups[1].Value );
        var sha256 = checksums[0].Groups[1].Success ? checksums[0].Groups[1].Value : null;
        var notarized = !text.Contains( ReleaseAssets.MacArchive( VersionInterpolation, notarized: false ), StringComparison.Ordinal );

        return new HomebrewCask( identity, version, sha256, notarized );
    }

    public string Text( ) =>
        $$"""
          # Generated by `smtool package homebrew` from packaging/identity.json and the release's SHA256SUMS; do not edit it by hand.
          # The tap {{TapRepository( Identity )}} serves it as {{CasksFolder}}/{{FileName}}. Its checksum stays :no_check until a release pins it.
          cask "{{Name}}" do
            version "{{Version}}"
            sha256 {{(Sha256 is null ? UnpinnedChecksum : $"\"{Sha256}\"")}}

            url "{{Download( )}}",
                verified: "{{Verified( )}}"
            name "{{BuildInfo.ProductName}}"
            desc "{{Description}}"
            homepage "{{Identity.Homepage}}"

            livecheck do
              url :url
              strategy :github_latest
            end

            depends_on arch: {{Architecture}}
            depends_on macos: {{MinimumMacOS}}

            app "{{MacBundleNames.App}}"

            zap trash: [
              "~/Library/Caches/{{MacBundleNames.Identifier}}",
              "~/Library/HTTPStorages/{{MacBundleNames.Identifier}}",
              "~/Library/Preferences/{{MacBundleNames.Identifier}}.plist",
              "~/Library/Saved Application State/{{MacBundleNames.Identifier}}.savedState",
            ]
          {{Caveats( )}}end

          """;

    /// <summary>An unsigned archive's caveats: how to open it past Gatekeeper, and that Screen Recording permission does not carry over.</summary>
    private string Caveats( ) => Notarized ? "" :
        $$"""

            caveats <<~EOS
              This build of {{BuildInfo.ProductName}} is signed ad hoc, not with a Developer ID, and is not notarized, so macOS
              refuses to open it at first. Open it once, then choose Open Anyway in System Settings > Privacy & Security.
              If macOS reports that the app is damaged, clear the quarantine attribute in Terminal.
                xattr -dr com.apple.quarantine /Applications/{{MacBundleNames.App}}
              After updating an unsigned build, Screen Recording may still look enabled while pointing at the old build.
              Remove {{BuildInfo.ProductName}} with the "-" button and add it again in Privacy & Security > Screen & System Audio Recording, or run
                tccutil reset ScreenCapture {{MacBundleNames.Identifier}}
              Then relaunch {{BuildInfo.ProductName}} and allow Screen Recording again.
            EOS

          """;

    private string Download( ) =>
        $"{Identity.Releases}/download/v{VersionInterpolation}/{ReleaseAssets.MacArchive( VersionInterpolation, Notarized )}";

    /// <summary>The download's host and repository, which Homebrew asks for when they differ from the homepage's host.</summary>
    private string Verified( )
    {
        var page = new Uri( Identity.Releases );

        return $"{page.Host}{page.AbsolutePath[..(page.AbsolutePath.LastIndexOf( '/' ) + 1)]}";
    }

    /// <summary>The release page's owner on GitHub: <c>https://github.com/OWNER/REPO/releases</c> gives OWNER.</summary>
    private static string Owner( PackageIdentity identity ) => new Uri( identity.Releases ).Segments[1].TrimEnd( '/' );
}
