namespace SharpMarker.Config.Storage;

/// <summary>Durable publication steps; fault tests wrap these same real filesystem calls.</summary>
public sealed record FileOperations( Action<string, Action<Stream>> WriteNewFile, Action<string, string, bool> Move, Action<string> FlushDirectory )
{
    public Action<string> Delete { get; init; } = File.Delete;

    public Action<string> DeleteDirectory { get; init; } = path => Directory.Delete( path );

    public Action<string> CreatePrivateDirectory { get; init; } = CreateDirectory;

    internal Func<string, FileStatus?> Status { get; init; } = FileStatus.OfLink;

    public Func<string, string> ResolvePath { get; init; } = NativeFiles.ResolvePath;

    public Func<string, bool> Exists { get; init; } = NativeFiles.Exists;

    public Func<string, bool> IsRegularFile { get; init; } = NativeFiles.IsRegularFile;

    public Func<string, bool> IsDirectory { get; init; } = NativeFiles.IsDirectory;

    /// <summary>Gives an existing file a second name in the same directory; false when the filesystem refuses links.</summary>
    public Func<string, string, bool> Link { get; init; } = NativeFiles.TryHardLink;

    /// <summary>Reads a regular file of at most the limit; settings files read through it, so a test can count what a save reads.</summary>
    public Func<string, long, byte[]> ReadRegular { get; init; } = NativeFiles.ReadRegular;

    /// <summary>Runs each time <see cref="TryLock"/> finds the lock held, before it tries again; concurrency tests observe the wait with it.</summary>
    public Action? LockContended { get; init; }

    /// <summary>The elapsed-time budget for writer-lock retries; concurrency tests share their handshake guard with this wait.</summary>
    public TimeSpan LockRetryBudget { get; init; } = TimeSpan.FromSeconds( LockDefaults.RetryBudgetSeconds );

    private static class LockDefaults
    {
        internal const int RetryBudgetSeconds = 2;
    }

    public static FileOperations Durable { get; } =
        new( Write, MoveFile, NativeFiles.FlushDirectory );

    /// <summary>
    /// Write-and-rename at a destination the user chose, as a file picked in a save dialog is written: new files take the folder's ordinary
    /// permissions, a file replaced on Windows keeps its own, and the folder may be on any drive the user can write to, without the local
    /// NTFS admission of profile storage.
    /// </summary>
    public static FileOperations UserFiles { get; } = new( WriteNewUserFile, UserFileMove.Move, _ => { } )
    {
        Exists = Path.Exists,
        IsRegularFile = path => EntryType( path ) == 0,
        IsDirectory = path => EntryType( path ) == FileAttributes.Directory
    };

    /// <summary>
    /// The operations for export destinations, such as the screenshot folder or a file picked in a save dialog: <see cref="UserFiles"/> on
    /// Windows and <see cref="Durable"/> elsewhere. The profile's own files keep the durable private writes everywhere.
    /// </summary>
    public static FileOperations Exports { get; } = OperatingSystem.IsWindows( ) ? UserFiles : Durable;

    /// <summary>Exports whose directory must restrict access to its contents, even under a shared export destination.</summary>
    public static FileOperations PrivateExports { get; } = Exports with { CreatePrivateDirectory = CreatePrivateExportDirectory };

    /// <summary>The kind of entry at <paramref name="path"/>; none for one that vanished, which is then neither a file nor a folder.</summary>
    internal static FileAttributes? EntryType( string path )
    {
        try
        {
            return File.GetAttributes( path ) & (FileAttributes.Directory | FileAttributes.ReparsePoint | FileAttributes.Device);
        }
        catch ( IOException error ) when ( error is FileNotFoundException or DirectoryNotFoundException )
        {
            return null;
        }
    }

    /// <summary>Writes and flushes a new file at an explicitly chosen export destination using its ordinary filesystem permissions.</summary>
    public static void WriteNewUserFile( string path, Action<Stream> write )
    {
        using var stream = new FileStream( path, FileMode.CreateNew, FileAccess.Write, FileShare.None );
        write( stream );
        stream.Flush( flushToDisk: true );
    }

    private static void MoveFile( string source, string destination, bool replace ) => MoveFile( source, destination, replace, beforeMove: null );

    /// <summary>
    /// Moves a staged file to its name beside it. Without <paramref name="replace"/> nothing there is replaced, not even a file that appears
    /// after every check: Windows moves with MoveFileEx without MOVEFILE_REPLACE_EXISTING, and Linux and macOS with
    /// <see cref="NativeFiles.MoveFileNoReplace(string, string, Action?)"/>, since File.Move there checks the name and then renames over it.
    /// <paramref name="beforeMove"/> runs just before the move, after this method's own checks.
    /// </summary>
    internal static void MoveFile( string source, string destination, bool replace, Action? beforeMove )
    {
        if ( OperatingSystem.IsWindows( ) )
        {
            beforeMove?.Invoke( );
            WindowsStorage.Move( source, destination, replace );
            return;
        }

        if ( !replace )
        {
            NativeFiles.MoveFileNoReplace( source, destination, beforeMove );
            return;
        }

        beforeMove?.Invoke( );
        File.Move( source, destination, overwrite: true );
    }

    private static void CreateDirectory( string path )
    {
        if ( OperatingSystem.IsLinux( ) || OperatingSystem.IsMacOS( ) )
        {
            Directory.CreateDirectory( path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
            NativeFiles.RestrictDirectory( path );
        }
        else
        {
            Directory.CreateDirectory( path );
        }
    }

    private static void CreatePrivateExportDirectory( string path )
    {
        if ( OperatingSystem.IsWindows( ) )
        {
            var directory = new DirectoryInfo( path );
            directory.Parent?.Create( );
            WindowsPrivateStorage.CreatePrivateDirectory( directory.FullName );

            return;
        }

        CreateDirectory( path );
    }

    private static void Write( string path, Action<Stream> write )
    {
        using var windowsParent = OperatingSystem.IsWindows( ) ? WindowsStorage.PinParent( path ) : null;
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None };
        if ( OperatingSystem.IsLinux( ) || OperatingSystem.IsMacOS( ) )
        {
            options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }

        using var stream = OperatingSystem.IsWindows( ) ? WindowsPrivateStorage.CreatePrivateFile( path ) : new FileStream( path, options );
        write( stream );
        stream.Flush( flushToDisk: true );
    }

    /// <summary>The exclusive lock at <paramref name="path"/>, as <see cref="NativeFiles.TryLock(string)"/> takes it, reporting each held try.</summary>
    public IDisposable? TryLock( string path ) => NativeFiles.TryLock( path, LockContended, LockRetryBudget );

    /// <summary>Publishes <paramref name="bytes"/> as a whole new file, as <see cref="Publish(string, Action{Stream}, bool, bool)"/> does.</summary>
    /// <param name="preserveMode">Whether the new file keeps the permissions of the regular file it replaces.</param>
    public void Publish( string path, ReadOnlyMemory<byte> bytes, bool replace = true, bool preserveMode = false ) =>
        Publish( path, stream => Write( stream, bytes, preserveMode ? path : null ), replace );

    /// <summary>Writes the bytes, first giving the new file the permissions of the regular file at <paramref name="modeOf"/>, if one is named.</summary>
    private static void Write( Stream stream, ReadOnlyMemory<byte> bytes, string? modeOf )
    {
        if ( (OperatingSystem.IsLinux( ) || OperatingSystem.IsMacOS( )) && modeOf is not null && NativeFiles.IsRegularFile( modeOf ) )
        {
            File.SetUnixFileMode( (( FileStream ) stream).SafeFileHandle, File.GetUnixFileMode( modeOf ) );
        }

        stream.Write( bytes.Span );
    }

    /// <summary>
    /// The one way a whole file is published: <paramref name="write"/> fills a new file under a temporary name beside <paramref name="path"/>,
    /// which is flushed and then moved into place, replacing a file there only when <paramref name="replace"/> says so. The directory is
    /// flushed after the move unless <paramref name="flushDirectory"/> leaves that to a caller that makes several names durable with one
    /// flush. A temporary left by a failure is removed.
    /// </summary>
    public void Publish( string path, Action<Stream> write, bool replace, bool flushDirectory = true )
        => PublishCore( path, write, replace, flushDirectory );

    internal void PublishVerified( string path, ReadOnlyMemory<byte> bytes, bool replace, bool preserveMode, Action verify ) =>
        PublishCore( path, stream => Write( stream, bytes, preserveMode ? path : null ), replace, flushDirectory: true, verify );

    private void PublishCore( string path, Action<Stream> write, bool replace, bool flushDirectory, Action? verify = null )
    {
        using var windowsParent = OperatingSystem.IsWindows( ) ? WindowsStorage.PinParent( path ) : null;
        var temporary = TemporaryFor( path );
        try
        {
            WriteNewFile( temporary, write );
            verify?.Invoke( );
            Move( temporary, path, replace );
            if ( flushDirectory )
            {
                FlushDirectory( Path.GetDirectoryName( Path.GetFullPath( path ) )! );
            }
        }
        finally
        {
            if ( NativeFiles.Exists( temporary ) )
            {
                Delete( temporary );
            }
        }
    }

    /// <summary>A new name beside <paramref name="path"/> for a file still being written; collection recognises it as unfinished.</summary>
    public static string TemporaryFor( string path ) => path +
                                                        StorageNames.Tmp +
                                                        Guid
                                                            .NewGuid( )
                                                            .ToString( GuidFormats.Compact );
}

/// <summary>Verified content may be reused only while inode, device, size and reported change time match.</summary>
public readonly record struct FileIdentity( ulong Inode, ulong Size, uint DeviceMajor, uint DeviceMinor, long? ChangeSeconds, uint? ChangeNanoseconds )
{
    public ulong FileIdHigh { get; init; }

    public bool CanTrust => ChangeSeconds is not null && ChangeNanoseconds is not null;
}
