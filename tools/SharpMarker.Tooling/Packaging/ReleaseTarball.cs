using System.Formats.Tar;
using System.IO.Compression;

namespace SharpMarker.Tooling;

/// <summary>
/// Writes a staged release folder as a reproducible <c>.tar.gz</c> and reads it back into a folder. Entries are sorted, owned by root,
/// stamped with the source commit's time and carry only the modes the staging gave them, so the same tree packs to the same bytes.
/// </summary>
public static class ReleaseTarball
{
    public const UnixFileMode ExecutableMode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
                                               UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute;

    public const UnixFileMode ReadableMode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead;

    /// <summary>Links carry every permission, as <c>ln -s</c> leaves them; only their target's mode counts.</summary>
    private const UnixFileMode LinkMode = ExecutableMode | UnixFileMode.GroupWrite | UnixFileMode.OtherWrite;

    private const string RootOwner = "root";

    /// <summary>Packs <paramref name="top"/> (the archive's single top directory) into <paramref name="archive"/>.</summary>
    public static void Write( string top, string archive, DateTimeOffset time )
    {
        var parent = Path.GetDirectoryName( Path.GetFullPath( top ) )!;
        var entries = Directory
            .EnumerateFileSystemEntries( top, "*", SearchOption.AllDirectories )
            .Prepend( top )
            .Select( path => Path.GetRelativePath( parent, path ) )
            .Order( StringComparer.Ordinal )
            .ToArray( );

        using var file = File.Create( archive );
        using var gzip = new GZipStream( file, CompressionLevel.SmallestSize );
        using var writer = new TarWriter( gzip, TarEntryFormat.Pax );
        foreach ( var name in entries )
        {
            WriteEntry( writer, Path.Combine( parent, name ), name, time );
        }
    }

    /// <summary>Unpacks a checked release archive below <paramref name="destination"/>, keeping its modes and relative links.</summary>
    public static void Extract( string archive, string destination )
    {
        using var file = File.OpenRead( archive );
        using var gzip = new GZipStream( file, CompressionMode.Decompress );
        using var reader = new TarReader( gzip );
        while ( reader.GetNextEntry( ) is { } entry )
        {
            ExtractEntry( entry, destination );
        }
    }

    private static void WriteEntry( TarWriter writer, string path, string name, DateTimeOffset time )
    {
        var link = new FileInfo( path ).LinkTarget;
        var type = EntryType( path, link );
        var entry = new PaxTarEntry( type, type is TarEntryType.Directory ? name + "/" : name )
        {
            Mode = link is null ? FileModes.Get( path ) : LinkMode,
            ModificationTime = time,
            Uid = 0,
            Gid = 0,
            UserName = RootOwner,
            GroupName = RootOwner
        };

        if ( link is not null )
        {
            entry.LinkName = link;
        }

        if ( type is not TarEntryType.RegularFile )
        {
            writer.WriteEntry( entry );

            return;
        }

        using var data = File.OpenRead( path );
        entry.DataStream = data;
        writer.WriteEntry( entry );
    }

    private static TarEntryType EntryType( string path, string? link )
    {
        if ( link is not null )
        {
            return TarEntryType.SymbolicLink;
        }

        return Directory.Exists( path ) ? TarEntryType.Directory : TarEntryType.RegularFile;
    }

    private static void ExtractEntry( TarEntry entry, string destination )
    {
        var path = Path.GetFullPath( Path.Combine( destination, entry.Name ) );
        if ( !path.StartsWith( Path.GetFullPath( destination ) + "/", StringComparison.Ordinal ) )
        {
            throw new InvalidDataException( "An archive entry leaves its folder: " + entry.Name );
        }

        switch ( entry.EntryType )
        {
            case TarEntryType.Directory:
                Directory.CreateDirectory( path );
                FileModes.Set( path, entry.Mode );

                return;
            case TarEntryType.SymbolicLink:
                File.CreateSymbolicLink( path, entry.LinkName );

                return;
            case TarEntryType.RegularFile or TarEntryType.V7RegularFile:
                entry.ExtractToFile( path, overwrite: false );
                FileModes.Set( path, entry.Mode );

                return;
        }

        throw new InvalidDataException( $"An archive entry is neither a folder, a file nor a link: {entry.Name} ({entry.EntryType})" );
    }
}
