using System.Globalization;
using System.Runtime.Versioning;
using System.Text;
using Wayscriber.Config;
using Wayscriber.Config.Storage;
using Wayscriber.Foundation;

namespace Wayscriber.WindowsLauncher;

/// <summary>Admits the two self-contained apps and verifies the publisher's exact file inventory.</summary>
[SupportedOSPlatform( OsPlatformNames.Windows )]
internal static class WindowsPreviewBundle
{
    internal static byte[] Verify( string root, WindowsInstallTree? installTree = null, bool requireManifest = false )
    {
        var files = new SortedDictionary<string, long>( StringComparer.Ordinal );
        ReadTree( root, "", files, installTree );
        var companion = $"{ConfiguratorProfileNames.CompanionDirectory}/";
        var previewApp = SelectPreviewApp( files, installTree );
        var companionApp = SelectCompanionApp( files, companion, installTree );
        var apps = RequiredFiles( previewApp, WindowsPreviewLayout.PreviewFile )
            .Concat( RequiredFiles( companionApp, WindowsPreviewLayout.CompanionFile, companion ) );
        foreach ( var path in apps )
        {
            if ( !files.TryGetValue( path, out var size ) || size == 0 )
            {
                throw new IOException( $"The {BuildInfo.ProductName} bundle is incomplete. Missing or empty file {Path.Combine( root, path )}" );
            }
        }

        var inventory = Encode( files );
        var manifest = Path.Combine( root, ManifestFile );
        if ( NativeFiles.Exists( manifest ) )
        {
            var published = NativeFiles.ReadRegular( manifest, MaximumInventoryBytes );
            if ( !published.AsSpan( ).SequenceEqual( inventory ) )
            {
                throw new InvalidDataException( $"The {BuildInfo.ProductName} bundle does not match its published file inventory: {root}" );
            }
        }
        else if ( requireManifest )
        {
            throw new IOException( $"The {BuildInfo.ProductName} bundle is missing its published file inventory: {root}" );
        }

        return inventory;
    }

    internal static void AddInventory( string root, byte[] inventory )
    {
        var manifest = Path.Combine( root, ManifestFile );
        if ( !NativeFiles.Exists( manifest ) )
        {
            FileOperations.Durable.Publish( manifest, inventory, replace: false );
        }
    }

    private static void ReadTree( string root, string relative, SortedDictionary<string, long> files, WindowsInstallTree? installTree )
    {
        using var pin = installTree?.OpenPrivateDirectory( root ) ?? NativeFiles.OpenDirectory( root );
        foreach ( var entry in new DirectoryInfo( root ).EnumerateFileSystemInfos( ) )
        {
            if ( (entry.Attributes & FileAttributes.ReparsePoint) != 0 )
            {
                throw new IOException( $"The {BuildInfo.ProductName} bundle contains a reparse point: {entry.FullName}" );
            }

            if ( entry is DirectoryInfo directory )
            {
                if ( installTree is not null || relative.Length > 0 ||
                     !entry.Name.Equals( WindowsPreviewLayout.LauncherFolder, StringComparison.OrdinalIgnoreCase ) )
                {
                    ReadTree( directory.FullName, $"{relative}{directory.Name}/", files, installTree );
                }

                continue;
            }

            installTree?.RequirePrivateFile( entry.FullName );
            if ( relative.Length > 0 || !entry.Name.Equals( ManifestFile, StringComparison.OrdinalIgnoreCase ) )
            {
                files.Add( relative + entry.Name, (( FileInfo ) entry).Length );
            }
        }
    }

    private static byte[] Encode( SortedDictionary<string, long> files )
    {
        var contents = new StringBuilder( InventoryVersion ).Append( '\n' );
        foreach ( var (path, size) in files )
        {
            contents.Append( size.ToString( CultureInfo.InvariantCulture ) ).Append( '\t' ).Append( path ).Append( '\n' );
        }

        var bytes = Encoding.UTF8.GetBytes( contents.ToString( ) );
        if ( bytes.Length > MaximumInventoryBytes )
        {
            throw new InvalidDataException( "The bundle's file inventory is too large." );
        }

        return bytes;
    }

    private static string SelectPreviewApp( SortedDictionary<string, long> files, WindowsInstallTree? installTree )
    {
        if ( installTree is null )
        {
            return WindowsPreviewLayout.PreviewApp;
        }

        if ( files.ContainsKey( WindowsPreviewLayout.PreviewApp + AssemblySuffix ) )
        {
            return WindowsPreviewLayout.PreviewApp;
        }

        if ( files.ContainsKey( WindowsPreviewLayout.FormerPreviewApp + AssemblySuffix ) )
        {
            return WindowsPreviewLayout.FormerPreviewApp;
        }

        if ( files.ContainsKey( WindowsPreviewLayout.LegacyPreviewApp + AssemblySuffix ) )
        {
            return WindowsPreviewLayout.LegacyPreviewApp;
        }

        return WindowsPreviewLayout.PreviewApp;
    }

    private static string SelectCompanionApp( SortedDictionary<string, long> files, string companion, WindowsInstallTree? installTree )
    {
        if ( installTree is null )
        {
            return ConfiguratorProfileNames.Executable;
        }

        if ( files.ContainsKey( companion + ConfiguratorProfileNames.Executable + AssemblySuffix ) )
        {
            return ConfiguratorProfileNames.Executable;
        }

        if ( files.ContainsKey( companion + WindowsPreviewLayout.LegacyCompanionApp + AssemblySuffix ) )
        {
            return WindowsPreviewLayout.LegacyCompanionApp;
        }

        return ConfiguratorProfileNames.Executable;
    }

    /// <summary>An app's renamed executable, the code files that keep its assembly name, and its runtime.</summary>
    private static IEnumerable<string> RequiredFiles( string app, string executable, string prefix = "" )
    {
        yield return prefix + executable;
        foreach ( var suffix in AppFiles )
        {
            yield return prefix + app + suffix;
        }

        foreach ( var file in RuntimeFiles )
        {
            yield return prefix + file;
        }
    }

    internal const string ManifestFile = WindowsPreviewLayout.InventoryFile;

    private const string InventoryVersion = "wayscriber-windows-preview-files-1";

    private const int MaximumInventoryBytes = 512 * 1024;

    private const string AssemblySuffix = ".dll";

    private static readonly string[] AppFiles = [AssemblySuffix, ".deps.json", ".runtimeconfig.json"];

    private static readonly string[] RuntimeFiles =
    [
        "coreclr.dll", "clrjit.dll", "hostfxr.dll", "hostpolicy.dll", "System.Private.CoreLib.dll", "Avalonia.dll", "Avalonia.Win32.dll"
    ];
}
