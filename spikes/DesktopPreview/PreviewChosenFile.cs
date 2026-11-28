using SharpMarker.Config.Storage;

namespace SharpMarker.DesktopPreview;

/// <summary>
/// The file a save dialog returned, and the file there the user agreed to replace. A regular file at the path when the dialog returns is one
/// its overwrite prompt asked about; the export replaces it only while it is still that file, unchanged. A name that was free then, or whose
/// approved file another program swapped or rewrote meanwhile, is never replaced: that file stays as it is, and the export fails with
/// <see cref="PreviewNameTakenException"/>.
/// <para>
/// Three narrow windows remain, listed in docs/windows/README.md. The dialog does not say what it asked, and this record is read only once
/// it has closed, so a file another program creates or replaces while its overwrite prompt is open, or in the instant after it closes,
/// counts as approved. The last check and the replacing move are two steps, so a file swapped in between them is replaced. Where no file
/// identity can be read, on a drive that reports none or on a path through a folder link such as an NTFS junction, a swapped or rewritten
/// file with the approved file's size and last-write time passes as the approved one.
/// </para>
/// </summary>
internal sealed record PreviewChosenFile( string Path, PreviewApprovedFile? Approved )
{
    /// <summary>Whether the user agreed to replace a file at <see cref="Path"/>.</summary>
    internal bool Replace => Approved is not null;

    /// <summary>The dialog's answer, read as soon as it returns; none when the dialog was canceled.</summary>
    internal static PreviewChosenFile? Of( string? path, FileOperations? files = null )
    {
        if ( path is null )
        {
            return null;
        }

        path = System.IO.Path.GetFullPath( path );
        var approved = (files ?? FileOperations.Exports).IsRegularFile( path ) ? PreviewApprovedFile.Read( path ) : null;

        return new( path, approved );
    }

    /// <summary>Whether the file at <see cref="Path"/> is still the approved one, unchanged.</summary>
    internal bool IsStillApproved( ) => Approved is { } approved && PreviewApprovedFile.Read( Path ) == approved;
}

/// <summary>
/// A file as the save dialog left it: its identity where the filesystem reports one, and its size and last write on every filesystem, so a
/// swapped or rewritten file no longer matches.
/// </summary>
internal readonly record struct PreviewApprovedFile( FileIdentity? Identity, long Size, DateTime Written )
{
    internal static PreviewApprovedFile? Read( string path )
    {
        try
        {
            var file = new FileInfo( path );
            if ( !file.Exists )
            {
                return null;
            }

            return new( ReadIdentity( path ), file.Length, file.LastWriteTimeUtc );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            return null;
        }
    }

    /// <summary>The filesystem's identity of the file; none where it reports none, as on some removable or network drives.</summary>
    private static FileIdentity? ReadIdentity( string path )
    {
        try
        {
            return NativeFiles.Identity( path );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            return null;
        }
    }
}

/// <summary>
/// A name that was free when the save dialog returned, which another file took before the export was saved. That file stays as it is; the
/// user exports again and chooses another name.
/// </summary>
internal sealed class PreviewNameTakenException( string path, Exception? taken = null )
    : IOException( $"Another file appeared at {path} during the export and was not replaced. Export again and choose another name.", taken )
{
    /// <summary>The notice the export fails with, in the user's language.</summary>
    internal static WorkerNotice Notice => WorkerNoticeId.ExportNameTaken;
}
