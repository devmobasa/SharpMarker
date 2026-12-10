using SharpMarker.Config.Storage;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Services.Capture;

/// <summary>
/// The private temporaries that saves write in the screenshot folder and leave there when their process is killed: a screenshot's or a
/// PDF's file, an unfinished Markdown staging folder and a replay's extensionless file. Each save collects those older than a day, as a
/// session save collects its own unfinished writes. Bundle saves collect unpublished staging folders in the separate bundle directory.
/// Completed Markdown folders and old replay files with extensions stay because they may be published exports.
/// </summary>
internal static class CaptureTemporaries
{
    /// <summary>How old a temporary must be before a save removes it. The bundle writer holds its folder lock during collection.</summary>
    private static readonly TimeSpan Age = TimeSpan.FromDays( 1 );

    private const int TemporaryIdCharacters = 32;

    /// <summary>
    /// Removes the temporaries in <paramref name="directory"/> last written more than a day before <paramref name="now"/>. A link is left
    /// alone, and so is anything that cannot be removed, for a later save; collecting never fails the save.
    /// </summary>
    internal static void Collect( string directory, DateTimeOffset now, FileOperations files, bool bundleStaging = false )
    {
        try
        {
            foreach ( var entry in Directory.EnumerateFileSystemEntries( directory ) )
            {
                if ( IsStale( entry, now, files, bundleStaging ) )
                {
                    Remove( entry, files );
                }
            }
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            // The folder could not be listed; the next save tries again.
        }
    }

    private static bool IsStale( string entry, DateTimeOffset now, FileOperations files, bool bundleStaging )
    {
        if ( !IsTemporary( entry, files, bundleStaging ) )
        {
            return false;
        }

        return File.GetLastWriteTimeUtc( entry ) < now.UtcDateTime - Age;
    }

    private static bool IsTemporary( string entry, FileOperations files, bool bundleStaging )
    {
        var name = Path.GetFileName( entry );
        if ( bundleStaging )
        {
            return HasTemporaryId( name, CaptureBundleWriter.StagingPrefix ) && files.IsDirectory( entry );
        }

        if ( HasTemporaryId( name, CaptureFileSaver.TemporaryPrefix ) || HasTemporaryId( name, ReplayExportService.TemporaryPrefix ) )
        {
            return files.IsRegularFile( entry );
        }

        if ( !HasTemporaryId( name, MarkdownExportService.TemporaryPrefix ) )
        {
            return false;
        }

        return files.IsDirectory( entry ) && !files.Exists( Path.Combine( entry, MarkdownExportService.DocumentName ) );
    }

    private static bool HasTemporaryId( string name, string prefix )
    {
        if ( name.Length != prefix.Length + TemporaryIdCharacters || !name.StartsWith( prefix, StringComparison.Ordinal ) )
        {
            return false;
        }

        return Guid.TryParseExact( name.AsSpan( prefix.Length ), ConfigTokens.GuidFormats.Compact, out _ );
    }

    /// <summary>Removes a temporary file, or a staging folder with the files in it; a link or a folder holding folders stays.</summary>
    private static void Remove( string entry, FileOperations files )
    {
        try
        {
            if ( files.IsRegularFile( entry ) )
            {
                files.Delete( entry );

                return;
            }

            if ( !files.IsDirectory( entry ) )
            {
                return;
            }

            foreach ( var file in Directory.GetFiles( entry ).Where( files.IsRegularFile ) )
            {
                files.Delete( file );
            }

            files.DeleteDirectory( entry );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            // Left for a later save.
        }
    }
}
