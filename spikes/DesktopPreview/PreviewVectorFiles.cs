using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using ExportTokens = SharpMarker.Services.TokenNames;

namespace SharpMarker.DesktopPreview;

/// <summary>
/// An export's chosen file replaces its destination only when the save dialog asked to; a numbered SVG batch publishes new files and keeps the
/// ones it published.
/// </summary>
internal sealed class PreviewVectorFiles( FileOperations? files = null )
{
    private readonly FileOperations _files = files ?? FileOperations.Exports;

    internal IReadOnlyList<string> Save( PreviewChosenFile chosen, IReadOnlyList<byte[]> payloads, bool numbered, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        if ( payloads.Count == 0 || payloads.Any( bytes => bytes.Length == 0 ) )
        {
            throw new InvalidDataException( "The export is empty." );
        }

        var path = Path.GetFullPath( chosen.Path );
        if ( numbered )
        {
            return SaveBatch( path, payloads, stop );
        }

        if ( payloads.Count != 1 )
        {
            throw new InvalidDataException( "Choose numbered files for an SVG batch." );
        }

        SaveChosenFile( chosen with { Path = path }, payloads[0], stop );

        return [path];
    }

    /// <summary>
    /// Saves the chosen file, replacing a regular file there only when the dialog asked the user to replace one. A name that was free then is
    /// published without replacing, so a file that appears there meanwhile stays and the save fails with <see cref="PreviewNameTakenException"/>.
    /// Any other entry, such as a link or a folder, is refused before anything is written.
    /// </summary>
    private void SaveChosenFile( PreviewChosenFile chosen, byte[] bytes, CancellationToken stop )
    {
        var path = chosen.Path;
        if ( _files.Exists( path ) && !_files.IsRegularFile( path ) )
        {
            throw new IOException( $"{path} is not a regular file, so it was not replaced." );
        }

        if ( !chosen.Replace && _files.Exists( path ) )
        {
            throw new PreviewNameTakenException( path );
        }

        var temporary = TemporaryPath( path );
        try
        {
            _files.WriteNewFile( temporary, stream => WriteChunks( stream, bytes, stop ) );
            stop.ThrowIfCancellationRequested( );
            MoveChosenFile( temporary, chosen );
            _files.FlushDirectory( Path.GetDirectoryName( path )! );
        }
        finally
        {
            if ( _files.Exists( temporary ) )
            {
                _files.Delete( temporary );
            }
        }
    }

    /// <summary>
    /// Moves the staged file into place. Only the file the dialog asked about, still unchanged, is replaced: a free name that another file took
    /// meanwhile, or an approved file another program swapped or rewrote, fails as taken, and that file stays. An approved file that is gone
    /// is published as a new file.
    /// </summary>
    private void MoveChosenFile( string temporary, PreviewChosenFile chosen )
    {
        var replace = chosen.IsStillApproved( );
        if ( chosen.Replace && !replace && _files.Exists( chosen.Path ) )
        {
            throw new PreviewNameTakenException( chosen.Path );
        }

        try
        {
            _files.Move( temporary, chosen.Path, replace );
        }
        catch ( IOException error ) when ( !replace && _files.Exists( chosen.Path ) )
        {
            throw new PreviewNameTakenException( chosen.Path, error );
        }
    }

    /// <summary>
    /// Publishes each page under the first free numbered name. When the batch stops part way, its own staged temporary is removed, and the
    /// pages it already published stay where they are, never deleted: another program may already have opened or replaced them. The failure
    /// then names those pages, their folder and the error that stopped the batch.
    /// </summary>
    private IReadOnlyList<string> SaveBatch( string path, IReadOnlyList<byte[]> payloads, CancellationToken stop )
    {
        var saved = new List<string>( payloads.Count );
        var directory = Path.GetDirectoryName( path )!;
        var stem = Path.GetFileNameWithoutExtension( path );
        try
        {
            for ( var index = 0; index < payloads.Count; index++ )
            {
                stop.ThrowIfCancellationRequested( );
                var name = stem + "-" + (index + 1).ToString( CultureInfo.InvariantCulture );
                var numbered = Path.Combine( directory, name + "." + ExportTokens.Svg );

                PublishNumberedFile( numbered, payloads[index], saved, stop );
            }

            stop.ThrowIfCancellationRequested( );

            return saved;
        }
        catch ( Exception error ) when ( saved.Count > 0 && error is not OutOfMemoryException )
        {
            throw new PreviewPagesKeptException( saved, error );
        }
    }

    /// <summary>
    /// Writes one page to a staged temporary, moves it to a free name without replacing anything and records it in
    /// <paramref name="saved"/> as soon as it is there, before the folder is flushed. The staged temporary is this batch's own and is removed
    /// whatever happens.
    /// </summary>
    private void PublishNumberedFile( string path, byte[] bytes, List<string> saved, CancellationToken stop )
    {
        var temporary = TemporaryPath( path );
        try
        {
            _files.WriteNewFile( temporary, stream => WriteChunks( stream, bytes, stop ) );
            for ( var collision = 0; collision <= Names.MaximumCollisionSuffix; collision++ )
            {
                var destination = CollisionPath( path, collision );
                if ( _files.Exists( destination ) )
                {
                    continue;
                }

                stop.ThrowIfCancellationRequested( );
                try
                {
                    _files.Move( temporary, destination, false );
                }
                catch ( IOException ) when ( _files.Exists( destination ) )
                {
                    continue;
                }

                saved.Add( destination );
                _files.FlushDirectory( Path.GetDirectoryName( path )! );

                return;
            }

            throw new IOException( "Export filenames are exhausted." );
        }
        finally
        {
            if ( _files.Exists( temporary ) )
            {
                _files.Delete( temporary );
            }
        }
    }

    private static string CollisionPath( string path, int collision )
    {
        if ( collision == 0 )
        {
            return path;
        }

        var name = Path.GetFileNameWithoutExtension( path ) + "_" + collision.ToString( CultureInfo.InvariantCulture );

        return Path.Combine( Path.GetDirectoryName( path )!, name + "." + ExportTokens.Svg );
    }

    private static void WriteChunks( Stream stream, byte[] bytes, CancellationToken stop )
    {
        for ( var offset = 0; offset < bytes.Length; offset += Names.WriteChunkBytes )
        {
            stop.ThrowIfCancellationRequested( );
            stream.Write( bytes, offset, Math.Min( Names.WriteChunkBytes, bytes.Length - offset ) );
        }
    }

    private static string TemporaryPath( string path )
    {
        var suffix = Guid
            .NewGuid( )
            .ToString( GuidFormats.Compact );

        return path + StorageNames.Tmp + suffix;
    }

    private static class Names
    {
        internal const int MaximumCollisionSuffix = 999;

        internal const int WriteChunkBytes = 1 << 20;
    }
}

/// <summary>
/// A numbered SVG export that stopped after publishing some of its pages. Those pages stay where they are; the message names them, their
/// folder and the error that stopped the export, which is also the inner exception.
/// </summary>
internal sealed class PreviewPagesKeptException( IReadOnlyList<string> pages, Exception stopped )
    : IOException( $"{stopped.Message} The pages saved before the export stopped stay in {Path.GetDirectoryName( pages[0] )}: " +
                   $"{string.Join( ", ", pages.Select( Path.GetFileName ) )}.", stopped )
{
    /// <summary>The full paths of the published pages, in page order.</summary>
    internal IReadOnlyList<string> Pages { get; } = [.. pages];
}
