using SharpMarker.Config;

namespace SharpMarker.Tooling;

/// <summary>
/// The Windows and macOS downloads one release publishes beside the Linux files. The macOS archive says in its name when it is only
/// signed ad hoc, so nobody mistakes it for the notarized app; each archive has a SHA-256 file of the same name.
/// </summary>
public static class ReleaseAssets
{
    /// <summary>The suffix of an archive's SHA-256 file, which holds one sha256sum line for it.</summary>
    public const string ChecksumSuffix = ".sha256";

    private const string ZipExtension = ".zip";

    private const string InstallerSuffix = "-setup.exe";

    private const string WindowsPlatform = "windows-x64";

    private const string MacPlatform = "macos-arm64";

    private const string UnsignedMark = "-unsigned";

    /// <summary>The Windows bundle's folder in its archive, as the installer takes it: <c>&lt;package&gt;-v&lt;version&gt;-windows-x64</c>.</summary>
    public static string WindowsFolder( PackageIdentity identity, string version ) => $"{identity.Package}-v{version}-{WindowsPlatform}";

    public static string WindowsArchive( PackageIdentity identity, string version ) => WindowsFolder( identity, version ) + ZipExtension;

    /// <summary>The Windows setup installer: <c>&lt;package&gt;-v&lt;version&gt;-windows-x64-setup.exe</c>.</summary>
    public static string WindowsInstaller( PackageIdentity identity, string version ) => WindowsFolder( identity, version ) + InstallerSuffix;

    /// <summary>The macOS archive: <c>Wayscriber-v&lt;version&gt;-macos-arm64.zip</c>, or <c>…-unsigned.zip</c> when it is not notarized.</summary>
    public static string MacArchive( string version, bool notarized ) =>
        $"{BuildInfo.ProductName}-v{version}-{MacPlatform}{(notarized ? "" : UnsignedMark)}{ZipExtension}";

    /// <summary>A sha256sum line for <paramref name="name"/>, as the SHA-256 file beside an archive holds it.</summary>
    public static string ChecksumLine( string hash, string name ) => $"{hash}  {name}\n";
}
