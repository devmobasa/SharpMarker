using System.IO.Compression;
using System.Security.Cryptography;
using SharpMarker.WindowsLauncher;

namespace SharpMarker.WindowsProof.Tests;

/// <summary>
/// The Windows release steps that run on any host: which files still need an Authenticode signature, read from real PE files (the
/// signed .NET runtime and this unsigned test assembly), and the archive of a sealed bundle with its SHA-256 file.
/// </summary>
public sealed class WindowsReleaseFilesTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "wayscriber-release-" );

    private static string SignedLibrary => typeof( object ).Assembly.Location;

    private static string UnsignedLibrary => typeof( WindowsReleaseFilesTests ).Assembly.Location;

    private string Bundle => Path.Combine( _root.FullName, "bundle" );

    [Fact]
    public void TheTestFilesAreASignedAndAnUnsignedPeFile( )
    {
        Assert.True( WindowsReleaseFiles.IsSigned( SignedLibrary ) );
        Assert.False( WindowsReleaseFiles.IsSigned( UnsignedLibrary ) );
    }

    [Fact]
    public void OnlyExecutablesAndLibrariesWithoutASignatureAreListedForSigning( )
    {
        WriteBundle( );

        string[] expected =
        [
            Path.Combine( Bundle, "companion", "wayscriber-configurator.exe" ),
            Path.Combine( Bundle, "launcher", "Wayscriber.exe" ),
            Path.Combine( Bundle, "wayscriber.exe" )
        ];
        Assert.Equal( expected.Order( StringComparer.Ordinal ), WindowsReleaseFiles.Unsigned( Bundle ) );
    }

    [Fact]
    public void TheArchiveHoldsTheSealedBundleUnderItsOwnNameBesideItsChecksum( )
    {
        WriteBundle( );
        File.WriteAllText( Path.Combine( Bundle, WindowsPreviewLayout.InventoryFile ), "inventory" );
        var archive = Path.Combine( _root.FullName, "wayscriber-v1.0.0-windows-x64.zip" );

        var hash = WindowsReleaseFiles.Archive( Bundle, archive );

        using ( var stream = File.OpenRead( archive ) )
        {
            Assert.Equal( Convert.ToHexStringLower( SHA256.HashData( stream ) ), hash );
        }

        Assert.Equal( $"{hash}  wayscriber-v1.0.0-windows-x64.zip\n", File.ReadAllText( archive + ".sha256" ) );
        using var zip = ZipFile.OpenRead( archive );
        string[] entries =
        [
            "wayscriber-v1.0.0-windows-x64/companion/wayscriber-configurator.exe",
            "wayscriber-v1.0.0-windows-x64/coreclr.dll",
            "wayscriber-v1.0.0-windows-x64/launcher/Wayscriber.exe",
            "wayscriber-v1.0.0-windows-x64/licenses/LICENSE.txt",
            "wayscriber-v1.0.0-windows-x64/windows-preview-files",
            "wayscriber-v1.0.0-windows-x64/wayscriber.exe"
        ];
        Assert.Equal( entries.Order( StringComparer.Ordinal ), zip.Entries.Select( entry => entry.FullName ).Order( StringComparer.Ordinal ) );
        Assert.Equal( "inventory", new StreamReader( zip.GetEntry( "wayscriber-v1.0.0-windows-x64/windows-preview-files" )!.Open( ) ).ReadToEnd( ) );
    }

    [Fact]
    public void AnUnsealedBundleOrAnExistingArchiveIsRefused( )
    {
        WriteBundle( );
        var archive = Path.Combine( _root.FullName, "wayscriber-v1.0.0-windows-x64.zip" );

        Assert.Throws<IOException>( ( ) => WindowsReleaseFiles.Archive( Bundle, archive ) );
        Assert.False( File.Exists( archive ) );

        File.WriteAllText( Path.Combine( Bundle, WindowsPreviewLayout.InventoryFile ), "inventory" );
        File.WriteAllText( archive, "earlier" );

        Assert.Throws<IOException>( ( ) => WindowsReleaseFiles.Archive( Bundle, archive ) );
        Assert.Equal( "earlier", File.ReadAllText( archive ) );
    }

    public void Dispose( ) => _root.Delete( recursive: true );

    /// <summary>A bundle laid out as the publisher writes it, with real PE files standing in for its executables and libraries.</summary>
    private void WriteBundle( )
    {
        foreach ( var folder in new[] { "companion", "launcher", "licenses" } )
        {
            Directory.CreateDirectory( Path.Combine( Bundle, folder ) );
        }

        File.Copy( UnsignedLibrary, Path.Combine( Bundle, "wayscriber.exe" ) );
        File.Copy( SignedLibrary, Path.Combine( Bundle, "coreclr.dll" ) );
        File.Copy( UnsignedLibrary, Path.Combine( Bundle, "companion", "wayscriber-configurator.exe" ) );
        File.Copy( UnsignedLibrary, Path.Combine( Bundle, "launcher", "Wayscriber.exe" ) );
        File.WriteAllText( Path.Combine( Bundle, "licenses", "LICENSE.txt" ), "MIT" );
    }
}
