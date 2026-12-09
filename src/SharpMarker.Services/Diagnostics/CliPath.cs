using System.Diagnostics;
using System.Xml;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using ConfigNames = SharpMarker.Config.ProtocolNames;

namespace SharpMarker.Services.Diagnostics;

public sealed record CliPathReading( string Path, string? Version );

public enum CliPathOutcome
{
    Unavailable, AddedOnWindows, Present, NeedsShellPath, Collision, Failed, NeedsApplications, DestinationOccupied
}

public sealed record CliPathResult( CliPathOutcome Outcome, string? Path = null );

/// <summary>Finds the first Wayscriber command on PATH and exposes the bundle command without replacing an existing entry.</summary>
public static partial class CliPath
{
    public static CliPathReading? Inspect( )
    {
        if ( OperatingSystem.IsWindows( ) )
        {
            return Inspect( WindowsFolders( ), windows: true );
        }

        return OperatingSystem.IsMacOS( ) ? Inspect( MacFolders( ), windows: false ) : null;
    }

    public static CliPathResult Install( )
    {
        try
        {
            if ( OperatingSystem.IsWindows( ) )
            {
                return InstallOnWindows( );
            }

            if ( OperatingSystem.IsMacOS( ) )
            {
                return InstallOnMac( );
            }

            return new( CliPathOutcome.Unavailable );
        }
        catch ( Exception error ) when ( IsPathFailure( error ) )
        {
            return new( CliPathOutcome.Failed );
        }
    }

    internal static CliPathReading? Inspect( IEnumerable<string> folders, bool windows )
    {
        var path = Find( folders, windows );

        return path is null ? null : new( path, ReadVersion( path, windows ) );
    }

    internal static CliPathResult InstallMac( string source, string home, IEnumerable<string> folders )
    {
        source = NativeFiles.ResolvePath( source );
        if ( !IsInstalledMacBundle( source, home ) )
        {
            return new( CliPathOutcome.NeedsApplications );
        }

        var existing = Find( folders, windows: false );
        var resolvedHome = NativeFiles.ResolvePath( home );
        var folder = Path.Combine( resolvedHome, UnixLocalDirectory, UnixShareDirectory, ConfigNames.AppId, BinDirectory );
        if ( existing is not null )
        {
            var collision = ResolveMacCollision( existing, folder );

            return ExistingCommand( existing, source, StringComparison.Ordinal, collision );
        }

        var resolvedFolder = NativeFiles.ResolvePath( folder );
        if ( !resolvedFolder.StartsWith( Path.TrimEndingDirectorySeparator( resolvedHome ) + Path.DirectorySeparatorChar, StringComparison.Ordinal ) )
        {
            return new( CliPathOutcome.Failed );
        }

        return LinkMacCommand( source, resolvedFolder );
    }

    internal static CliPathResult InstallWindows( string settingsFolder, IEnumerable<string> folders, string? userPath, Action<string> write )
    {
        var root = WindowsBundlePath.RootFromSettings( settingsFolder );
        if ( root is null )
        {
            return new( CliPathOutcome.Unavailable );
        }

        var source = WindowsBundlePath.Console( root );
        if ( !File.Exists( source ) )
        {
            return new( CliPathOutcome.Unavailable );
        }

        var existing = Find( folders, windows: true );
        if ( existing is not null )
        {
            return ExistingCommand( existing, source, StringComparison.OrdinalIgnoreCase );
        }

        var folder = Path.GetDirectoryName( source )!;
        if ( folder.Contains( WindowsSeparator ) || folder.Contains( '%' ) )
        {
            return new( CliPathOutcome.Failed, source );
        }

        var separator = string.IsNullOrEmpty( userPath ) || userPath.EndsWith( WindowsSeparator ) ? "" : WindowsSeparator.ToString( );
        write( string.Concat( userPath, separator, folder ) );

        return new( CliPathOutcome.AddedOnWindows, source );
    }

    private static CliPathOutcome ResolveMacCollision( string command, string folder )
    {
        var parent = Path.GetDirectoryName( command )!;

        try
        {
            var sameFolder = parent == folder || NativeFiles.ResolvePath( parent ) == NativeFiles.ResolvePath( folder );

            return sameFolder ? CliPathOutcome.DestinationOccupied : CliPathOutcome.Collision;
        }
        catch ( Exception error ) when ( IsPathFailure( error ) )
        {
            return CliPathOutcome.Collision;
        }
    }

    private static CliPathResult LinkMacCommand( string source, string folder )
    {
        var link = Path.Combine( folder, ConfigNames.AppId );
        try
        {
            Directory.CreateDirectory( folder );
            File.CreateSymbolicLink( link, source );

            return new( CliPathOutcome.NeedsShellPath, link );
        }
        catch ( Exception error ) when ( IsPathFailure( error ) )
        {
            if ( !HasEntry( link ) )
            {
                return new( CliPathOutcome.Failed );
            }

            var result = ExistingCommand( link, source, StringComparison.Ordinal, CliPathOutcome.DestinationOccupied );

            return result.Outcome == CliPathOutcome.Present ? new( CliPathOutcome.NeedsShellPath, link ) : result;
        }
    }

    private static CliPathResult ExistingCommand( string path, string source, StringComparison comparison, CliPathOutcome collision = CliPathOutcome.Collision )
    {
        var outcome = string.Equals( ResolveLink( path ), ResolveLink( source ), comparison ) ? CliPathOutcome.Present : collision;

        return new( outcome, path );
    }

    private static bool HasEntry( string path )
    {
        try
        {
            return Path.Exists( path ) || new FileInfo( path ).LinkTarget is not null;
        }
        catch ( Exception error ) when ( IsPathFailure( error ) )
        {
            return false;
        }
    }

    private static string ResolveLink( string path )
    {
        try
        {
            return File.ResolveLinkTarget( path, returnFinalTarget: true )?.FullName ?? path;
        }
        catch ( Exception error ) when ( IsPathFailure( error ) )
        {
            return path;
        }
    }

    private static string? Find( IEnumerable<string> folders, bool windows )
    {
        var names = windows ? WindowsCommandNames( ) : [ConfigNames.AppId];
        foreach ( var folder in folders )
        {
            foreach ( var name in names )
            {
                var candidate = Path.Combine( folder, name );
                if ( IsRunnable( candidate, windows ) )
                {
                    return candidate;
                }
            }
        }

        return null;
    }

    private static bool IsRunnable( string path, bool windows )
    {
        try
        {
            return File.Exists( path ) &&
                   (windows || !OperatingSystem.IsWindows( ) && (File.GetUnixFileMode( path ) & ExecuteBits) != 0);
        }
        catch ( Exception error ) when ( IsPathFailure( error ) )
        {
            return false;
        }
    }

    private static string? ReadVersion( string path, bool windows )
    {
        try
        {
            var productVersion = windows ? FileVersionInfo.GetVersionInfo( WindowsVersionFile( path ) ).ProductVersion : ReadMacVersion( ResolveLink( path ) );
            var version = BuildInfo.Parse( productVersion ).Version;

            return version == BuildInfo.UnknownVersion ? null : version;
        }
        catch ( Exception error ) when ( IsPathFailure( error ) || error is InvalidDataException or XmlException )
        {
            return null;
        }
    }

    private static bool IsPathFailure( Exception error ) =>
        error is IOException or UnauthorizedAccessException or System.Security.SecurityException or ArgumentException or System.ComponentModel.Win32Exception;
}
