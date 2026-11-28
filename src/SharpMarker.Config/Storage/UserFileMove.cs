namespace SharpMarker.Config.Storage;

/// <summary>
/// Moves a staged user file into place. On Windows a regular file the user chose to replace keeps its security descriptor, as ReplaceFile
/// keeps it, so writing over a restricted file does not give the new contents the folder's wider permissions; a new file takes the folder's
/// ordinary ones. Elsewhere the move is an ordinary rename.
/// </summary>
internal static class UserFileMove
{
    /// <summary>
    /// Moves <paramref name="source"/> to <paramref name="destination"/>. <paramref name="replace"/> says that a regular file was there when
    /// the save started, which the user chose to replace; otherwise nothing there is ever replaced.
    /// </summary>
    internal static void Move( string source, string destination, bool replace ) =>
        Move( source, destination, replace, OperatingSystem.IsWindows( ), ReplaceKeepingSecurity, File.Move );

    /// <summary>
    /// With <paramref name="keepSecurity"/>, a destination that was absent when the save started is published with a move that never
    /// replaces, and a file that appeared there meanwhile fails the save as a conflict and stays as it is. A regular file that was there is
    /// replaced in place; one that is gone by now is published as a new file, the same way. Any other entry, such as a link or a folder, is
    /// refused: its type can change, so nothing is ever renamed over it. Without <paramref name="keepSecurity"/> the move is a rename.
    /// <paramref name="replaceFile"/> takes the staged file, the destination and a backup name beside it.
    /// </summary>
    internal static void Move( string source, string destination, bool replace, bool keepSecurity, Action<string, string, string> replaceFile,
        Action<string, string, bool> move )
    {
        if ( !keepSecurity )
        {
            move( source, destination, replace );

            return;
        }

        if ( !replace )
        {
            PublishNew( source, destination, move );

            return;
        }

        switch ( FileOperations.EntryType( destination ) )
        {
            case null:
                PublishNew( source, destination, move );

                break;
            case 0:
                ReplaceInPlace( source, destination, replaceFile, move );

                break;
            default:
                throw new IOException( $"{destination} is not a regular file, so it was not replaced." );
        }
    }

    /// <summary>
    /// Publishes the staged file under a name that was free when the save started, never replacing what is there now. A file that another
    /// program put there first stays as it is, and the save fails as a conflict; the staged file is the caller's to remove.
    /// </summary>
    private static void PublishNew( string source, string destination, Action<string, string, bool> move )
    {
        try
        {
            move( source, destination, false );
        }
        catch ( IOException error ) when ( Path.Exists( destination ) )
        {
            throw new IOException( $"Another file appeared at {destination} while this one was being saved, so it was not replaced. Save again " +
                                   "to replace it.", error );
        }
    }

    /// <summary>
    /// Replaces the regular file at <paramref name="destination"/>, which waits under a backup name beside it until the replacement is done,
    /// so a failure never loses it. ReplaceFile documents one failure, ERROR_UNABLE_TO_MOVE_REPLACEMENT_2, that leaves the replaced file under
    /// the backup name: it goes back to its own name and the failure is reported. Its other failures, such as a read-only destination or access
    /// rules that cannot be merged, leave both names as they were and are reported as they are. Only a destination that was gone before the
    /// call touched it is published as a new file, and then without replacing, as <see cref="PublishNew"/> publishes one.
    /// </summary>
    private static void ReplaceInPlace( string source, string destination, Action<string, string, string> replaceFile,
        Action<string, string, bool> move )
    {
        var backup = BackupFor( destination );
        try
        {
            replaceFile( source, destination, backup );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            if ( Path.Exists( backup ) )
            {
                Restore( backup, destination, move, error );

                throw;
            }

            if ( error is FileNotFoundException && !Path.Exists( destination ) && Path.Exists( source ) )
            {
                PublishNew( source, destination, move );

                return;
            }

            throw;
        }

        RemoveBackup( backup );
    }

    /// <summary>
    /// Puts the replaced file back under its own name after a failed replacement. When another entry has taken that name, or the move back
    /// fails, the file stays under the backup name, and the failure says where.
    /// </summary>
    private static void Restore( string backup, string destination, Action<string, string, bool> move, Exception failure )
    {
        Exception? restore = null;
        if ( !Path.Exists( destination ) )
        {
            try
            {
                move( backup, destination, false );

                return;
            }
            catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
            {
                restore = error;
            }
        }

        throw new IOException( $"Could not replace {destination}. The file it held is kept as {backup}.",
            restore is null ? failure : new AggregateException( failure, restore ) );
    }

    /// <summary>Removes the replaced file once its replacement is in place; one that cannot be removed is reported where it stays.</summary>
    private static void RemoveBackup( string backup )
    {
        try
        {
            File.Delete( backup );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            throw new IOException( $"The file was replaced, but the file it replaced is still kept as {backup}.", error );
        }
    }

    /// <summary>A new name beside <paramref name="destination"/> for the file it holds while a replacement is under way.</summary>
    private static string BackupFor( string destination ) => $"{destination}{Names.Backup}{Guid.NewGuid( ).ToString( GuidFormats.Compact )}";

    private static void ReplaceKeepingSecurity( string source, string destination, string backup ) =>
        File.Replace( source, destination, backup, ignoreMetadataErrors: false );

    private static class Names
    {
        /// <summary>Marks the name a replaced user file keeps until its replacement is in place.</summary>
        internal const string Backup = ".replaced-";
    }
}
