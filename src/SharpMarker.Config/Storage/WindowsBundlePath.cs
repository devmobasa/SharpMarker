using System.Text;

namespace SharpMarker.Config.Storage;

/// <summary>The installed Windows bundle layout shared by the installer and Diagnostics.</summary>
public static class WindowsBundlePath
{
    public const string Executable = $"{ProtocolNames.AppId}.exe";

    public const string ConsoleFolder = "bin";

    public const string DirectBundleFolder = "app";

    public const string PointerFile = "active-bundle";

    private const string PointerVersion = "wayscriber-windows-preview-1";

    private const string BundlesFolder = "bundles";

    private const string BundleIdFormat = "N";

    private const int MaximumPointerBytes = 256;

    public static string Bundles( string root ) => Path.Combine( root, BundlesFolder );

    public static string DirectBundle( string root ) => Path.Combine( root, DirectBundleFolder );

    public static string Version( string root, Guid id ) => Path.Combine( Bundles( root ), id.ToString( BundleIdFormat ) );

    public static string Console( string root ) => Path.Combine( root, ConsoleFolder, Executable );

    public static string? RootFromSettings( string settingsFolder )
    {
        var trimmed = Path.TrimEndingDirectorySeparator( settingsFolder );
        var leaf = Path.GetFileName( trimmed );
        var bundle = Directory.GetParent( trimmed );
        if ( bundle is null )
        {
            return null;
        }

        if ( string.Equals( leaf, ConfiguratorProfileNames.CompanionDirectory, StringComparison.OrdinalIgnoreCase ) &&
             string.Equals( bundle.Name, DirectBundleFolder, StringComparison.OrdinalIgnoreCase ) )
        {
            var directRoot = bundle.Parent?.FullName;
            if ( directRoot is not null && !File.Exists( Path.Combine( directRoot, PointerFile ) ) )
            {
                return directRoot;
            }

            return null;
        }

        var bundles = bundle.Parent;
        if ( !Guid.TryParseExact( bundle.Name, BundleIdFormat, out _ ) ||
             !string.Equals( bundles?.Name, BundlesFolder, StringComparison.OrdinalIgnoreCase ) )
        {
            return null;
        }

        return bundles?.Parent?.FullName;
    }

    public static (Guid Active, Guid? Previous) ReadPointer( string path )
    {
        var bytes = NativeFiles.ReadRegular( path, MaximumPointerBytes );
        var parts = Encoding.UTF8.GetString( bytes ).Split( '\n' );
        if ( parts is not [PointerVersion, var activeId, var previousId, ""] || !Guid.TryParseExact( activeId, BundleIdFormat, out var active ) ||
             active == Guid.Empty )
        {
            throw new InvalidDataException( $"The {BuildInfo.ProductName} bundle pointer is invalid." );
        }

        if ( previousId.Length == 0 )
        {
            return (active, null);
        }

        if ( !Guid.TryParseExact( previousId, BundleIdFormat, out var previous ) || previous == Guid.Empty || previous == active )
        {
            throw new InvalidDataException( $"The previous {BuildInfo.ProductName} bundle pointer is invalid." );
        }

        return (active, previous);
    }

    public static byte[] EncodePointer( Guid active, Guid? previous ) => Encoding.UTF8.GetBytes( $"{PointerVersion}\n{active:N}\n{previous:N}\n" );
}
