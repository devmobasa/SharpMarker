using System.IO.Compression;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using SharpMarker.Config;

namespace SharpMarker.WindowsLauncher;

/// <summary>
/// The release steps between publishing a bundle and uploading it: which executables and libraries still need an Authenticode signature,
/// and the zip archive users download. A release publishes its bundle unsealed and signs it before sealing, because a signature changes
/// the file sizes that the sealed inventory records; only a sealed bundle is archived, so the installer can check the extracted copy.
/// </summary>
public static class WindowsReleaseFiles
{
    /// <summary>The suffix of the archive's SHA-256 file, which holds one sha256sum line for it.</summary>
    public const string ChecksumSuffix = ".sha256";

    private static readonly string[] CodeExtensions = [".exe", ".dll"];

    /// <summary>
    /// The full paths of every executable and library in the bundle that carries no Authenticode signature, in path order. Files that
    /// arrive signed, such as the .NET runtime's, keep their publisher's signature.
    /// </summary>
    public static IReadOnlyList<string> Unsigned( string bundle ) => Directory
        .EnumerateFiles( bundle, "*", SearchOption.AllDirectories )
        .Where( IsCode )
        .Where( path => !IsSigned( path ) )
        .Order( StringComparer.Ordinal )
        .ToArray( );

    /// <summary>True when the PE file has a certificate table, where Windows finds its Authenticode signature.</summary>
    public static bool IsSigned( string path )
    {
        using var stream = File.OpenRead( path );
        using var reader = new PEReader( stream );

        return reader.PEHeaders.PEHeader is { CertificateTableDirectory.Size: > 0 };
    }

    /// <summary>
    /// Writes the sealed bundle into the new zip archive <paramref name="archive"/>, under one folder named after the archive, writes its
    /// SHA-256 file beside it, and returns the archive's SHA-256.
    /// </summary>
    public static string Archive( string bundle, string archive )
    {
        if ( !File.Exists( Path.Combine( bundle, WindowsPreviewLayout.InventoryFile ) ) )
        {
            throw new IOException( $"Seal the {BuildInfo.ProductName} bundle before archiving it, so the installer can check the extracted copy: {bundle}" );
        }

        if ( Path.Exists( archive ) )
        {
            throw new IOException( $"The archive already exists: {archive}" );
        }

        var folder = Path.GetFileNameWithoutExtension( archive );
        using ( var zip = ZipFile.Open( archive, ZipArchiveMode.Create ) )
        {
            foreach ( var path in Directory.EnumerateFiles( bundle, "*", SearchOption.AllDirectories ).Order( StringComparer.Ordinal ) )
            {
                var entry = Path
                    .GetRelativePath( bundle, path )
                    .Replace( Path.DirectorySeparatorChar, '/' );

                zip.CreateEntryFromFile( path, $"{folder}/{entry}", CompressionLevel.Optimal );
            }
        }

        string hash;
        using ( var stream = File.OpenRead( archive ) )
        {
            hash = Convert.ToHexStringLower( SHA256.HashData( stream ) );
        }

        File.WriteAllText( archive + ChecksumSuffix, $"{hash}  {Path.GetFileName( archive )}\n" );

        return hash;
    }

    private static bool IsCode( string path ) => CodeExtensions.Contains( Path.GetExtension( path ), StringComparer.OrdinalIgnoreCase );
}
