using System.Globalization;
using SharpMarker.Config.Storage;

namespace SharpMarker.Services.Diagnostics;

/// <summary>The bounded files of one log run and the retention of completed runs, for the Windows and macOS apps.</summary>
internal sealed class WindowsLogFiles : IDisposable
{
    private const string Current = "current.log";

    private const string Previous = "previous.log";

    private const string Drops = "dropped.txt";

    private const int SegmentBytes = 1024 * 1024;

    private const int RetainedCompletedRuns = 8;

    private readonly IDisposable _root;

    private readonly IDisposable _lease;

    private readonly IDisposable _run;

    private readonly string _directory;

    private readonly TimeProvider _time;

    private FileStream? _stream;

    private bool _needsRotation;

    private WindowsLogFiles( IDisposable root, IDisposable lease, IDisposable run, string directory, TimeProvider time )
    {
        _root = root;
        _lease = lease;
        _run = run;
        _directory = directory;
        _time = time;
    }

    internal static WindowsLogFiles Open( string root, TimeProvider time )
    {
        Directory.CreateDirectory( root );
        var pin = NativeFiles.OpenDirectory( root );
        var name = string.Create( CultureInfo.InvariantCulture, $"run-{time.GetUtcNow( ).UtcTicks:D19}-{Guid.NewGuid( ):N}" );
        var path = Path.Combine( root, name );
        IDisposable? lease = null;
        IDisposable? run = null;
        try
        {
            lease = NativeFiles.TryLock( LeasePath( path ) );
            if ( lease is null )
            {
                throw new IOException( "Could not acquire a new log run lease." );
            }

            Directory.CreateDirectory( path );
            run = NativeFiles.OpenDirectory( path );
            CollectCompleted( root, time );

            return new( pin, lease, run, path, time );
        }
        catch
        {
            run?.Dispose( );
            lease?.Dispose( );
            pin.Dispose( );
            throw;
        }
    }

    internal bool Write( byte[] bytes )
    {
        var current = Path.Combine( _directory, Current );
        if ( _stream is { } stream && stream.Length + bytes.Length > SegmentBytes )
        {
            stream.Dispose( );
            _stream = null;
            _needsRotation = true;
        }

        if ( _needsRotation )
        {
            try
            {
                File.Move( current, Path.Combine( _directory, Previous ), overwrite: true );
                _needsRotation = false;
            }
            catch ( Exception error ) when ( error is UnauthorizedAccessException || error is IOException && (error.HResult & 0xffff) is 32 or 33 )
            {
                // Windows can report access denied when replacing an open destination, even when the reader shares deletion.
                return false;
            }
        }

        _stream ??= CreatePrivate( current, FileShare.Read | FileShare.Delete );
        _stream.Write( bytes );
        _stream.Flush( );

        return true;
    }

    internal void WriteDropSummary( byte[] bytes )
    {
        using var stream = CreatePrivate( Path.Combine( _directory, Drops ), FileShare.Read );
        stream.Write( bytes );
        stream.Flush( );
    }

    public void Dispose( )
    {
        try
        {
            _stream?.Dispose( );
        }
        finally
        {
            _run.Dispose( );
            _lease.Dispose( );
            try
            {
                CollectCompleted( Path.GetDirectoryName( _directory )!, _time );
            }
            finally
            {
                _root.Dispose( );
            }
        }
    }

    private static void CollectCompleted( string root, TimeProvider time )
    {
        var completed = 0;
        foreach ( var directory in Directory.EnumerateDirectories( root ).OrderDescending( StringComparer.Ordinal ) )
        {
            if ( IsRunDirectory( directory ) && CountOrPrune( directory, completed >= RetainedCompletedRuns ) )
            {
                completed++;
            }
        }

        foreach ( var lease in Directory.EnumerateFiles( root, "run-*.lock" ) )
        {
            var directory = Path.ChangeExtension( lease, null );
            if ( IsRunDirectory( directory ) && !Directory.Exists( directory ) )
            {
                CollectAbandonedLease( lease, directory, time );
            }
        }
    }

    private static void CollectAbandonedLease( string path, string directory, TimeProvider time )
    {
        try
        {
            if ( !NativeFiles.IsRegularFile( path ) || File.GetLastWriteTimeUtc( path ) > time.GetUtcNow( ).UtcDateTime.AddHours( -1 ) )
            {
                return;
            }

            using ( var lease = TryLockExisting( path ) )
            {
                if ( lease is null || Directory.Exists( directory ) )
                {
                    return;
                }
            }

            File.Delete( path );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            // A publisher or another log process still has this lease.
        }
    }

    private static bool CountOrPrune( string directory, bool prune )
    {
        var path = LeasePath( directory );
        try
        {
            if ( !NativeFiles.IsRegularFile( path ) || !NativeFiles.IsDirectory( directory ) )
            {
                return false;
            }

            using ( var lease = TryLockExisting( path ) )
            {
                if ( lease is null )
                {
                    return false;
                }

                if ( !prune )
                {
                    return true;
                }

                using ( NativeFiles.OpenDirectory( directory ) )
                {
                    var entries = Directory.GetFileSystemEntries( directory );
                    if ( entries.Any( entry => Path.GetFileName( entry ) is not (Current or Previous or Drops) || !NativeFiles.IsRegularFile( entry ) ) )
                    {
                        return true;
                    }

                    foreach ( var entry in entries )
                    {
                        File.Delete( entry );
                    }
                }

                Directory.Delete( directory );
            }

            File.Delete( path );

            return true;
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            // A run can be open in a log viewer or already collected by another process.
            return false;
        }
    }

    /// <summary>Creates a new file that only its user can read; Windows also lets administrators read it.</summary>
    private static FileStream CreatePrivate( string path, FileShare share )
    {
        if ( OperatingSystem.IsWindows( ) )
        {
            return NativeFiles.CreatePrivateWindowsFile( path, share );
        }

        var options = new FileStreamOptions
        {
            Mode = FileMode.CreateNew,
            Access = FileAccess.Write,
            Share = share,
            UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite
        };

        return new( path, options );
    }

    /// <summary>Takes the lease of a lock file that the caller found, without waiting for its owner; null while another process holds it.</summary>
    private static IDisposable? TryLockExisting( string path )
    {
        if ( OperatingSystem.IsWindows( ) )
        {
            return NativeFiles.TryLockExistingWindows( path );
        }

        return NativeFiles.TryLockOnce( path );
    }

    private static bool IsRunDirectory( string path )
    {
        var name = Path.GetFileName( path );

        return name.Length == 56 && name.StartsWith( "run-", StringComparison.Ordinal ) && name[23] == '-' &&
               long.TryParse( name.AsSpan( 4, 19 ), NumberStyles.None, CultureInfo.InvariantCulture, out _ ) &&
               Guid.TryParseExact( name.AsSpan( 24 ), "N", out _ );
    }

    private static string LeasePath( string directory ) => $"{directory}.lock";
}
