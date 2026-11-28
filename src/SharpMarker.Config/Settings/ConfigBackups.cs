using System.Globalization;
using SharpMarker.Config.Storage;

namespace SharpMarker.Config;

/// <summary>Exclusive, durable copies beside the configured path, with bounded history belonging only to that file.</summary>
internal static class ConfigBackups
{
    internal static void Create( string path, string target, byte[] bytes, FileOperations files )
    {
        var backup = WriteCopy( path, target, bytes, files );
        Prune( path, target, backup, files );
    }

    private static string WriteCopy( string path, string target, byte[] bytes, FileOperations files )
    {
        var timestamp = DateTime.Now.ToString( LocalNames.TimestampFormat, CultureInfo.InvariantCulture );
        var stem = path + "." + timestamp;
        var mode = OperatingSystem.IsLinux( ) || OperatingSystem.IsMacOS( ) ? File.GetUnixFileMode( target ) : default;
        for ( var index = NextSuffix( path, timestamp ); ; index++ )
        {
            var suffix = index == 0 ? "" : "-" + index.ToString( CultureInfo.InvariantCulture );
            var backup = stem + suffix + LocalNames.Extension;
            var created = false;
            try
            {
                files.WriteNewFile( backup, stream =>
                {
                    created = true;
                    if ( OperatingSystem.IsLinux( ) || OperatingSystem.IsMacOS( ) )
                    {
                        File.SetUnixFileMode( (( FileStream ) stream).SafeFileHandle, mode );
                    }

                    stream.Write( bytes );
                } );
                files.FlushDirectory( Path.GetDirectoryName( path )! );

                return backup;
            }
            catch ( IOException error ) when ( !created && IsCreateCollision( error ) && NativeFiles.Exists( backup ) )
            {
                // CreateNew refused a claimed name; only the next suffix may be tried.
            }
            catch
            {
                if ( created )
                {
                    files.Delete( backup );
                }

                throw;
            }
        }
    }

    private static bool IsCreateCollision( IOException error )
    {
        var code = error.HResult & LocalNames.ErrorCodeMask;

        return code is LocalNames.UnixAlreadyExists or LocalNames.FileExists or LocalNames.AlreadyExists;
    }

    private static int NextSuffix( string path, string timestamp )
    {
        var prefix = Path.GetFileName( path ) + ".";
        var next = 0;
        try
        {
            foreach ( var file in Directory.EnumerateFileSystemEntries( Path.GetDirectoryName( path )! ) )
            {
                var backup = ParseName( file, prefix );
                if ( backup is { Suffix: < int.MaxValue } && HasTimestamp( backup, timestamp ) )
                {
                    next = Math.Max( next, backup.Suffix + 1 );
                }
            }
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            // Exclusive creation still handles collisions if the directory cannot be enumerated.
        }

        return next;
    }

    private static bool HasTimestamp( Backup backup, string timestamp )
    {
        return backup.Timestamp.ToString( LocalNames.TimestampFormat, CultureInfo.InvariantCulture ) == timestamp;
    }

    private static void Prune( string path, string target, string newest, FileOperations files )
    {
        try
        {
            var protectedPaths = new[] { path, target, newest }
                .Select( NativeFiles.ResolvePath )
                .ToHashSet( StringComparer.Ordinal );
            var backups = NewestFirst( ReadCandidates( path, protectedPaths ) )
                .Skip( LocalNames.MaximumBackups - 1 );
            var deleted = false;
            foreach ( var backup in backups )
            {
                try
                {
                    if ( !IsPrunable( backup.Path, protectedPaths ) )
                    {
                        continue;
                    }

                    files.Delete( backup.Path );
                    deleted = true;
                }
                catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
                {
                    // Retention is best effort; the next save can retry this entry.
                }
            }

            if ( deleted )
            {
                files.FlushDirectory( Path.GetDirectoryName( path )! );
            }
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            // The backup is already durable. Enumeration or prune flushing must not refuse publication.
        }
    }

    private static List<Backup> ReadCandidates( string path, HashSet<string> protectedPaths )
    {
        var prefix = Path.GetFileName( path ) + ".";
        var backups = new List<Backup>( );
        foreach ( var file in Directory.EnumerateFileSystemEntries( Path.GetDirectoryName( path )! ) )
        {
            try
            {
                var backup = ParseName( file, prefix );
                if ( backup is not null && IsPrunable( file, protectedPaths ) )
                {
                    backups.Add( backup with { Written = File.GetLastWriteTimeUtc( file ) } );
                }
            }
            catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
            {
                // An unreadable entry does not prevent pruning the other regular backups.
            }
        }

        return backups;
    }

    private static bool IsPrunable( string path, HashSet<string> protectedPaths )
    {
        return NativeFiles.IsRegularFile( path ) && !protectedPaths.Contains( NativeFiles.ResolvePath( path ) );
    }

    /// <summary>A backup file: its name's local timestamp and suffix, and when it was written.</summary>
    private sealed record Backup( string Path, DateTime Timestamp, int Suffix )
    {
        internal DateTime Written { get; init; }
    }

    /// <summary>
    /// The backups, newest first. Names carry local time, which goes back an hour when daylight saving ends, so the time each was written
    /// orders them, and the name only between backups written at the same moment.
    /// </summary>
    private static IEnumerable<Backup> NewestFirst( List<Backup> backups ) => backups
        .OrderByDescending( backup => backup.Written )
        .ThenByDescending( backup => backup.Timestamp )
        .ThenByDescending( backup => backup.Suffix );

    private static Backup? ParseName( string path, string prefix )
    {
        var name = Path.GetFileName( path );
        if ( name.Length < prefix.Length + LocalNames.TimestampLength + LocalNames.Extension.Length ||
             !name.StartsWith( prefix, StringComparison.Ordinal ) || !name.EndsWith( LocalNames.Extension, StringComparison.Ordinal ) )
        {
            return null;
        }

        var stamp = name.AsSpan( prefix.Length, name.Length - prefix.Length - LocalNames.Extension.Length );
        if ( stamp.Length < LocalNames.TimestampLength ||
             !DateTime.TryParseExact( stamp[..LocalNames.TimestampLength], LocalNames.TimestampFormat, CultureInfo.InvariantCulture,
                 DateTimeStyles.None, out var timestamp ) )
        {
            return null;
        }

        var suffix = 0;
        if ( stamp.Length > LocalNames.TimestampLength && !TryReadSuffix( stamp[LocalNames.TimestampLength..], out suffix ) )
        {
            return null;
        }

        return new( path, timestamp, suffix );
    }

    private static bool TryReadSuffix( ReadOnlySpan<char> text, out int suffix )
    {
        suffix = 0;

        return text.Length > 1 && text[0] == '-' && text[1] != '0' &&
               int.TryParse( text[1..], NumberStyles.None, CultureInfo.InvariantCulture, out suffix ) && suffix > 0;
    }
}

file static class LocalNames
{
    internal const int ErrorCodeMask = 0xFFFF;

    internal const int UnixAlreadyExists = 17;

    internal const int FileExists = 80;

    internal const int AlreadyExists = 183;

    internal const string TimestampFormat = "yyyyMMdd_HHmmss";

    internal const int TimestampLength = 15;

    internal const string Extension = ".bak";

    internal const int MaximumBackups = 5;
}
