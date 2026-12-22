using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Interaction.Operations;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Services.Capture;

/// <summary>Publication and directory durability are separate outcomes; a warning still names the published file.</summary>
public closed record CaptureFileResult
{
    private CaptureFileResult( )
    {
    }

    public sealed record Published( string Path ) : CaptureFileResult;

    public sealed record PublishedUnconfirmed( string Path, WorkerNotice Warning ) : CaptureFileResult;

    public sealed record NotPublished( WorkerNotice Failure ) : CaptureFileResult;
}

/// <summary>Publish a flushed screenshot or PDF without replacing an earlier one.</summary>
public sealed class CaptureFileSaver( FileOperations? files = null )
{
    /// <summary>How the name of a save's temporary file begins, beside the file it becomes.</summary>
    internal const string TemporaryPrefix = LocalNames.CaptureTmp;

    private readonly FileOperations _files = files ?? FileOperations.Exports;

    /// <summary>How much is written between checks for cancellation.</summary>
    private const int Chunk = 1 << 20;

    /// <summary>The highest number a name gets to stay clear of earlier files with the same name.</summary>
    private const int MostNumberedNames = 999;

    /// <summary>
    /// Resolves the configured screenshot directory as every configured path is, with <see cref="ConfigPaths.Expand"/>, and creates it; both
    /// capture and opening the folder use it.
    /// </summary>
    public static string PrepareDirectory( string directory )
    {
        var full = ConfigPaths.Expand( directory );
        Directory.CreateDirectory( full );

        return full;
    }

    /// <remarks>
    /// Canceling stops the write between chunks and before publication, and leaves no file: a canceled export must not appear as saved.
    /// </remarks>
    public CaptureFileResult Save( string directory, string template, CaptureName name, string extension, byte[] bytes, DateTimeOffset now,
        CancellationToken stop = default ) => Save( directory, template, name, extension, bytes, now, stop, directoryResolved: false );

    /// <param name="directoryResolved">Use an already resolved path literally, including any environment-variable tokens in its name.</param>
    public CaptureFileResult Save( string directory, string template, CaptureName name, string extension, byte[] bytes, DateTimeOffset now,
        CancellationToken stop, bool directoryResolved ) =>
        Save( directory, template, name, extension, bytes, now, stop, directoryResolved, collectTemporaries: true );

    internal CaptureFileResult Save( string directory, string template, CaptureName name, string extension, byte[] bytes, DateTimeOffset now,
        CancellationToken stop, bool directoryResolved, bool collectTemporaries )
    {
        var suffix = extension switch
        {
            TokenNames.Jpg or TokenNames.Jpeg => "jpg",
            TokenNames.Pdf => "pdf",
            TokenNames.Svg => "svg",
            _ => "png"
        };

        string? published = null;
        string? temporary = null;
        try
        {
            if ( bytes.Length == 0 )
            {
                return new CaptureFileResult.NotPublished( suffix == TokenNames.Pdf ? WorkerNoticeId.PdfEmpty : WorkerNoticeId.ScreenshotEmpty );
            }

            directory = directoryResolved ? Directory.CreateDirectory( directory ).FullName : PrepareDirectory( directory );
            if ( collectTemporaries )
            {
                CaptureTemporaries.Collect( directory, now, _files );
            }

            var file = CaptureFilename.Format( template, name, now );
            temporary = TemporaryIn( directory );

            _files.WriteNewFile( temporary, stream =>
            {
                for ( var offset = 0; offset < bytes.Length; offset += Chunk )
                {
                    stop.ThrowIfCancellationRequested( );
                    stream.Write( bytes, offset, Math.Min( Chunk, bytes.Length - offset ) );
                }
            } );

            published = MoveToFreeName( directory, file, suffix, temporary, stop );
            if ( published is null )
            {
                var failure = suffix == TokenNames.Pdf ? WorkerNoticeId.PdfNamesExhausted : WorkerNoticeId.ScreenshotNamesExhausted;

                return new CaptureFileResult.NotPublished( failure );
            }

            temporary = null;
            _files.FlushDirectory( directory );

            return new CaptureFileResult.Published( published );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException or ArgumentException )
        {
            var failure = SaveFailure( suffix, published, error.Message );
            if ( published is null )
            {
                return new CaptureFileResult.NotPublished( failure );
            }

            return new CaptureFileResult.PublishedUnconfirmed( published, failure );
        }
        finally
        {
            if ( temporary is not null && _files.Exists( temporary ) )
            {
                _files.Delete( temporary );
            }
        }
    }

    /// <summary>
    /// Moves a finished file into place under the template's name, without replacing an earlier one. When the folder's flush after the move
    /// fails, the file is published all the same and comes back with <paramref name="unconfirmed"/>, as a screenshot comes back with its
    /// warning. A file on another filesystem, which no rename can move, is copied and flushed beside its name first, so the name still
    /// appears only with the whole file behind it. The original then stays, for the caller to remove once it needs it no more.
    /// </summary>
    /// <param name="stop">
    /// Checked between the chunks of a copy and before the move, which is the point of no return: once the file is in place it stays published.
    /// </param>
    public CaptureFileResult Publish( string directory, string template, CaptureName name, string suffix, string temporary, DateTimeOffset now,
        WorkerNotice unconfirmed, CancellationToken stop = default )
    {
        var path = BringToFreeName( directory, CaptureFilename.Format( template, name, now ), suffix, temporary, stop );
        if ( path is null )
        {
            return new CaptureFileResult.NotPublished( WorkerNoticeId.ScreenshotNamesExhausted );
        }

        try
        {
            _files.FlushDirectory( directory );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            return new CaptureFileResult.PublishedUnconfirmed( path, unconfirmed );
        }

        return new CaptureFileResult.Published( path );
    }

    /// <summary>Moves <paramref name="source"/> to the first free name, or a copy of it when it lies on another filesystem.</summary>
    private string? BringToFreeName( string directory, string file, string suffix, string source, CancellationToken stop )
    {
        try
        {
            return MoveToFreeName( directory, file, suffix, source, stop );
        }
        catch ( IOException error ) when ( NativeFiles.IsAcrossFilesystems( error ) )
        {
            return CopyToFreeName( directory, file, suffix, source, stop );
        }
    }

    /// <summary>Copies <paramref name="source"/> into the folder under a temporary name and moves the copy into place; a copy cut short is removed.</summary>
    private string? CopyToFreeName( string directory, string file, string suffix, string source, CancellationToken stop )
    {
        var copy = TemporaryIn( directory );
        try
        {
            _files.WriteNewFile( copy, output => CopyInChunks( source, output, stop ) );

            return MoveToFreeName( directory, file, suffix, copy, stop );
        }
        finally
        {
            if ( _files.Exists( copy ) )
            {
                _files.Delete( copy );
            }
        }
    }

    private static void CopyInChunks( string source, Stream output, CancellationToken stop )
    {
        using var input = File.OpenRead( source );
        var chunk = new byte[Chunk];
        int read;
        while ( (read = input.Read( chunk )) > 0 )
        {
            stop.ThrowIfCancellationRequested( );
            output.Write( chunk, 0, read );
        }
    }

    private static string TemporaryIn( string directory )
    {
        var id = Guid.NewGuid( ).ToString( ConfigTokens.GuidFormats.Compact );

        return Path.Combine( directory, LocalNames.CaptureTmp + id );
    }

    /// <summary>
    /// Moves <paramref name="temporary"/> to the first free name for <paramref name="file"/>: the name itself, then the name numbered up to
    /// <see cref="MostNumberedNames"/>, never over an earlier file; none when every name is taken.
    /// </summary>
    private string? MoveToFreeName( string directory, string file, string suffix, string temporary, CancellationToken stop )
    {
        for ( var collision = 0; collision <= MostNumberedNames; collision++ )
        {
            var path = Path.Combine( directory, file + Numbered( collision ) + LocalNames.CurrentDirectory + suffix );
            if ( _files.Exists( path ) )
            {
                continue;
            }

            stop.ThrowIfCancellationRequested( );
            try
            {
                _files.Move( temporary, path, false );

                return path;
            }
            catch ( IOException ) when ( _files.Exists( path ) )
            {
                // Taken meanwhile: the next name.
            }
        }

        return null;
    }

    private static string Numbered( int collision ) => collision == 0 ? "" : LocalNames.Underscore + collision.ToString( CultureInfo.InvariantCulture );

    private static WorkerNotice SaveFailure( string suffix, string? published, string error )
    {
        if ( published is null )
        {
            return suffix == TokenNames.Pdf ? new PdfSaveFailedNotice( error ) : new ScreenshotSaveFailedNotice( error );
        }

        return suffix == TokenNames.Pdf ? new PdfDurabilityUnconfirmedNotice( error ) : new ScreenshotDurabilityUnconfirmedNotice( error );
    }


}

file static class LocalNames
{
    internal const string CaptureTmp = ".capture.tmp-";

    internal const string CurrentDirectory = ".";

    internal const string Underscore = "_";
}
