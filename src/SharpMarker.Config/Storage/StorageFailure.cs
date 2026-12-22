namespace SharpMarker.Config.Storage;

/// <summary>What stopped a storage operation, where the system's answer tells the user what to do about it.</summary>
public enum StorageFailureCause
{
    /// <summary>A cause that the exception does not narrow down.</summary>
    Other,

    /// <summary>The disk is full, or the user's quota on it.</summary>
    DiskFull,

    /// <summary>The file or folder refuses this user, or its file system is mounted read-only.</summary>
    NotPermitted,

    /// <summary>The folder that holds the file is no longer there.</summary>
    FolderMissing,

    /// <summary>The file is, or would be, larger than its limit.</summary>
    TooLarge
}

/// <summary>
/// A failed storage operation: its cause, the file it was for and the exception. A result carries it unchanged to the notice, which words
/// the cause, and to the log, which records all of it.
/// </summary>
public sealed record StorageFailure( StorageFailureCause Cause, string Path, Exception Exception )
{
    public static StorageFailure From( string path, Exception exception ) => new( CauseOf( path, exception ), path, exception );

    private static StorageFailureCause CauseOf( string path, Exception exception )
    {
        // A publication that also failed to clean up wraps the failure that says why.
        for ( var error = exception; error is not null; error = error.InnerException )
        {
            var cause = Narrowed( path, error );
            if ( cause != StorageFailureCause.Other )
            {
                return cause;
            }
        }

        return StorageFailureCause.Other;
    }

    private static StorageFailureCause Narrowed( string path, Exception error ) => error switch
    {
        FileTooLargeException => StorageFailureCause.TooLarge,
        UnauthorizedAccessException => StorageFailureCause.NotPermitted,
        IOException when SystemCodes.IsDiskFull( error.HResult ) => StorageFailureCause.DiskFull,
        IOException when SystemCodes.IsNotPermitted( error.HResult ) => StorageFailureCause.NotPermitted,
        IOException when SystemCodes.IsMissing( error.HResult ) && !FolderExists( path ) => StorageFailureCause.FolderMissing,
        _ => StorageFailureCause.Other
    };

    private static bool FolderExists( string path ) => Directory.Exists( System.IO.Path.GetDirectoryName( System.IO.Path.GetFullPath( path ) ) );

    /// <summary>The codes an <see cref="IOException"/> carries as its HResult: the errno itself on Unix, and a Win32 error's HRESULT on Windows.</summary>
    private static class SystemCodes
    {
        private const int NoEntry = 2;

        private const int OperationNotPermitted = 1;

        private const int AccessDenied = 13;

        private const int NoSpace = 28;

        private const int ReadOnlyFileSystem = 30;

        private const int LinuxQuotaExceeded = 122;

        private const int MacQuotaExceeded = 69;

        private const int WindowsFileNotFound = unchecked(( int ) 0x80070002);

        private const int WindowsPathNotFound = unchecked(( int ) 0x80070003);

        private const int WindowsAccessDenied = unchecked(( int ) 0x80070005);

        private const int WindowsWriteProtected = unchecked(( int ) 0x80070013);

        private const int WindowsHandleDiskFull = unchecked(( int ) 0x80070027);

        private const int WindowsDiskFull = unchecked(( int ) 0x80070070);

        internal static bool IsDiskFull( int code ) => code is NoSpace or WindowsDiskFull or WindowsHandleDiskFull || code == QuotaExceeded;

        internal static bool IsNotPermitted( int code ) =>
            code is OperationNotPermitted or AccessDenied or ReadOnlyFileSystem or WindowsAccessDenied or WindowsWriteProtected;

        internal static bool IsMissing( int code ) => code is NoEntry or WindowsFileNotFound or WindowsPathNotFound;

        private static int QuotaExceeded => OperatingSystem.IsMacOS( ) ? MacQuotaExceeded : LinuxQuotaExceeded;
    }
}
