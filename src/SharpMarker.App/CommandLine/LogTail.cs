using SharpMarker.Config;
using SharpMarker.Config.Storage;

namespace SharpMarker.App;

internal static class LogTail
{
    private const int PollMilliseconds = 200;

    private const int UnixNoSuchFile = 2;

    private const int UnixNotDirectory = 20;

    internal static int Run( LaunchOptions options, AppPaths paths, TextWriter output, TextWriter errors, TimeProvider time )
    {
        var path = options.ResolveLogPath( paths );
        if ( !NativeFiles.Exists( path ) )
        {
            errors.WriteLine( CliText.For( options.Language ).Format( CliCaption.NoLog, path ) );

            return CliExit.NotFound;
        }

        using var stop = new CancellationTokenSource( );
        ConsoleCancelEventHandler interrupt = ( _, args ) =>
        {
            args.Cancel = true;
            stop.Cancel( );
        };

        Console.CancelKeyPress += interrupt;
        try
        {
            ReadAsync( path, options.LogLines, options.FollowLog, output, time, stop.Token )
                .GetAwaiter( )
                .GetResult( );
        }
        catch ( OperationCanceledException ) when ( stop.IsCancellationRequested )
        {
        }
        finally
        {
            Console.CancelKeyPress -= interrupt;
        }

        return CliExit.Done;
    }

    internal static async Task ReadAsync( string path, int lines, bool follow, TextWriter output, TimeProvider time, CancellationToken stop,
        Func<string, StreamReader>? open = null )
    {
        open ??= Open;
        var reader = open( NativeFiles.ResolvePath( path ) );
        try
        {
            WriteTail( reader, lines, output );
            if ( !follow )
            {
                return;
            }

            using var timer = new PeriodicTimer( TimeSpan.FromMilliseconds( PollMilliseconds ), time );
            while ( await timer.WaitForNextTickAsync( stop )
                       .ConfigureAwait( false ) )
            {
                Drain( reader, output );
                var replacement = OpenReplacement( path, reader, open );
                if ( replacement is not null )
                {
                    using var previous = reader;
                    reader = replacement;
                    Drain( previous, output );
                    Drain( reader, output );
                }
            }
        }
        finally
        {
            reader.Dispose( );
        }
    }

    private static StreamReader Open( string path ) => new( new FileStream( NativeFiles.OpenRegular( path ), FileAccess.Read ) );

    private static StreamReader? OpenReplacement( string path, StreamReader reader, Func<string, StreamReader> open )
    {
        var target = path;
        FileIdentity? current = null;
        try
        {
            target = NativeFiles.ResolvePath( path );
            var stream = ( FileStream ) reader.BaseStream;
            current = NativeFiles.Identity( target );
            var opened = NativeFiles.Identity( stream.SafeFileHandle );
            if ( current is null || IsSameFile( current.Value, opened ) && stream.Length >= stream.Position )
            {
                return null;
            }

            return open( target );
        }
        catch ( IOException error ) when ( IsTransientOpenFailure( error, target, current ) )
        {
            // A rotation can leave the path missing or replace it again during the guarded open.
            return null;
        }
    }

    private static bool IsTransientOpenFailure( IOException error, string target, FileIdentity? before )
    {
        if ( error.HResult is UnixNoSuchFile or UnixNotDirectory )
        {
            return true;
        }

        return before is { } id ? !IsSameFile( id, NativeFiles.Identity( target ) ) : !NativeFiles.Exists( target );
    }

    private static bool IsSameFile( FileIdentity current, FileIdentity? opened ) =>
        opened is { } id && (current.Inode, current.FileIdHigh, current.DeviceMajor, current.DeviceMinor) ==
                            (id.Inode, id.FileIdHigh, id.DeviceMajor, id.DeviceMinor);

    private static void WriteTail( StreamReader reader, int lines, TextWriter output )
    {
        if ( lines == 0 )
        {
            reader.BaseStream.Seek( 0, SeekOrigin.End );

            return;
        }

        var retained = new Queue<string>( );
        while ( reader.ReadLine( ) is { } line )
        {
            if ( retained.Count == lines )
            {
                retained.Dequeue( );
            }

            retained.Enqueue( line );
        }

        foreach ( var line in retained )
        {
            output.WriteLine( line );
        }

        output.Flush( );
    }

    private static void Drain( StreamReader reader, TextWriter output )
    {
        while ( reader.ReadLine( ) is { } line )
        {
            output.WriteLine( line );
        }

        output.Flush( );
    }
}
