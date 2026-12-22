using System.Buffers;
using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.Services.Processes;

public enum ProcessFailure
{
    Start, Timeout, Canceled, OutputLimit, Input
}

/// <summary>Whether the helper belongs to this process or deliberately continues after its parent exits.</summary>
public enum ChildLifetime
{
    Owned, SurviveParent
}

public sealed record ProcessLimits(
    TimeSpan Deadline,
    int OutputBytes = 32 * 1024 * 1024,
    int ErrorBytes = 4096,
    bool DetachedAfterSuccess = false,
    bool HoldInputOpen = false,
    TimeSpan? StartupDeadline = null,
    TimeSpan? InputCloseGrace = null,
    ChildLifetime Lifetime = ChildLifetime.Owned,
    bool CreateNoWindow = false,
    string? WorkingDirectory = null );

public sealed record ProcessResult( int ExitCode, byte[] Output, string Error, ProcessFailure? Failure = null )
{
    /// <summary>The native start error says the executable or its path was not found; other start failures do not imply absence.</summary>
    public bool ExecutableMissing { get; init; }

    public WorkerNotice? Feedback { get; init; }

    public bool Success => ExitCode == 0 && Failure is null;

    public string Text => Encoding.UTF8.GetString( Output );
}

/// <summary>Owns a helper and all accessed pipes. Detached success is reserved for clipboard ownership.</summary>
/// <param name="time">The clock every limit of a run is measured on; none is the system's.</param>
public sealed class ProcessRunner( TimeProvider? time = null ) : IProcessRunner
{
    /// <summary>The pooled pieces a helper's output is read into, small enough to stay off the large-object heap.</summary>
    private const int DrainChunkBytes = 64 * 1024;

    /// <summary>How long a pipe that a detached child still holds open is read after the helper exits.</summary>
    private static readonly TimeSpan HeldPipeWindow = TimeSpan.FromMilliseconds( 500 );

    /// <param name="feed">Writes the helper's input as it is made, for input too large to hold; the input closes when it returns.</param>
    public async Task<ProcessResult> RunAsync( string executable, IReadOnlyList<string> arguments, ProcessLimits limits, ReadOnlyMemory<byte>? input = null,
        CancellationToken cancellationToken = default, Func<ReadOnlyMemory<byte>, bool>? ready = null,
        IReadOnlyDictionary<string, string?>? environment = null, Func<Stream, CancellationToken, Task>? feed = null )
    {
        if ( limits.Deadline != Timeout.InfiniteTimeSpan )
        {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual( limits.Deadline, TimeSpan.Zero );
        }

        ArgumentOutOfRangeException.ThrowIfNegative( limits.OutputBytes );
        ArgumentOutOfRangeException.ThrowIfNegative( limits.ErrorBytes );
        using var child = new Process { StartInfo = StartInfo( executable, arguments, environment, limits ) };

        try
        {
            cancellationToken.ThrowIfCancellationRequested( );
            child.Start( );
        }
        catch ( Win32Exception error )
        {
            return new( -1, [], error.Message, ProcessFailure.Start ) { ExecutableMissing = IsExecutableMissing( error ) };
        }
        catch ( OperationCanceledException )
        {
            return new( -1, [], "Canceled", ProcessFailure.Canceled );
        }

        using var expiry = Expiry( );
        expiry.CancelAfter( limits.StartupDeadline ?? limits.Deadline );
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource( cancellationToken, expiry.Token );
        using var drainsStop = CancellationTokenSource.CreateLinkedTokenSource( deadline.Token );
        using var inputStop = CancellationTokenSource.CreateLinkedTokenSource( deadline.Token );
        using var writer = InputOf( child, given: input.HasValue || feed is not null || limits.HoldInputOpen );
        using var output = child.StandardOutput;
        using var errors = child.StandardError;
        var overflow = 0;
        var becameReady = false;

        void ObserveOutput( ReadOnlyMemory<byte> bytes )
        {
            var reportsReady = ready?.Invoke( bytes ) == true;
            if ( !becameReady && reportsReady )
            {
                becameReady = true;
                expiry.CancelAfter( limits.Deadline );
            }
        }

        var stdout = DrainAsync( output.BaseStream, limits.OutputBytes, drainsStop.Token, ( ) =>
        {
            Interlocked.Exchange( ref overflow, 1 );
            deadline.Cancel( );
        }, ObserveOutput );

        var stderr = DrainAsync( errors.BaseStream, limits.ErrorBytes, drainsStop.Token );
        var writing = Writing( writer, input, feed, limits, inputStop.Token );

        var drains = Task.WhenAll( stdout, stderr );
        ProcessFailure? failure = null;
        try
        {
            await child
                .WaitForExitAsync( deadline.Token )
                .ConfigureAwait( false );

            if ( limits.DetachedAfterSuccess && child.ExitCode == 0 )
            {
                drainsStop.Cancel( );
            }

            await ReadToEndAfterExitAsync( drains, ( ) => PipeEnds.AllWritersClosed( output.BaseStream ) && PipeEnds.AllWritersClosed( errors.BaseStream ),
                    drainsStop, HeldPipeWindow, time, deadline.Token )
                .ConfigureAwait( false );

            if ( limits.HoldInputOpen && feed is not null )
            {
                inputStop.Cancel( );
            }

            if ( !await writing.ConfigureAwait( false ) && child.ExitCode == 0 && !(limits.HoldInputOpen && feed is not null) )
            {
                failure = ProcessFailure.Input;
            }
        }
        catch ( OperationCanceledException )
        {
            failure = Volatile.Read( ref overflow ) != 0 ? ProcessFailure.OutputLimit :
                cancellationToken.IsCancellationRequested ? ProcessFailure.Canceled : ProcessFailure.Timeout;
        }
        finally
        {
            deadline.Cancel( );
            drainsStop.Cancel( );
            if ( limits.InputCloseGrace is { } grace && writer is not null && !child.HasExited )
            {
                writer.Dispose( );
                try
                {
                    await WithinAsync( child.WaitForExitAsync( CancellationToken.None ), grace, time )
                        .ConfigureAwait( false );
                }
                catch ( TimeoutException )
                {
                    // A stuck editor is killed after its liveness pipe has closed.
                }
            }

            await StopAsync( child )
                .ConfigureAwait( false );

            await drains.ConfigureAwait( false );
            await writing.ConfigureAwait( false );
        }

        failure = Volatile.Read( ref overflow ) != 0 ? ProcessFailure.OutputLimit : failure;

        return new( child.ExitCode, await stdout.ConfigureAwait( false ), Encoding.UTF8.GetString( await stderr.ConfigureAwait( false ) ), failure );
    }

    /// <summary>A source that ends a run once its limit has passed on this runner's clock.</summary>
    private CancellationTokenSource Expiry( ) => time is null ? new( ) : new( Timeout.InfiniteTimeSpan, time );

    /// <summary>Waits for the task for at most the limit on the given clock, the system's when there is none.</summary>
    private static Task WithinAsync( Task task, TimeSpan limit, TimeProvider? time ) => time is null ? task.WaitAsync( limit ) : task.WaitAsync( limit, time );

    private static bool IsExecutableMissing( Win32Exception error ) => error.NativeErrorCode == StartErrors.FileNotFound ||
        OperatingSystem.IsWindows( ) && error.NativeErrorCode == StartErrors.PathNotFound;

    /// <summary>
    /// The helper's input, or none when the caller gives it nothing: the helper then reads the end of its input at once. It never shares
    /// this process's own input. From a background job of a terminal, a helper that touches the terminal, as ffmpeg does for its key
    /// commands, would stop the whole job, this process included.
    /// </summary>
    private static Stream? InputOf( Process child, bool given )
    {
        var input = child.StandardInput.BaseStream;
        if ( given )
        {
            return input;
        }

        CloseInput( input );

        return null;
    }

    private static Task<bool> Writing( Stream? writer, ReadOnlyMemory<byte>? input, Func<Stream, CancellationToken, Task>? feed, ProcessLimits limits,
        CancellationToken stop )
    {
        if ( writer is null )
        {
            return Task.FromResult( true );
        }

        return feed is null ? WriteAsync( writer, input ?? ReadOnlyMemory<byte>.Empty, stop, close: !limits.HoldInputOpen ) : FeedAsync( writer, feed, stop );
    }

    private static async Task<bool> FeedAsync( Stream writer, Func<Stream, CancellationToken, Task> feed, CancellationToken stop )
    {
        try
        {
            await feed( writer, stop )
                .ConfigureAwait( false );

            return true;
        }
        catch ( Exception error ) when ( error is IOException or ObjectDisposedException or OperationCanceledException )
        {
            return false;
        }
        finally
        {
            CloseInput( writer );
        }
    }

    /// <summary>The helper sees the end of its input whatever became of the feed, so it can never wait for more until its deadline.</summary>
    private static void CloseInput( Stream writer )
    {
        try
        {
            writer.Close( );
        }
        catch ( Exception error ) when ( error is IOException or ObjectDisposedException )
        {
            // The helper has gone; its exit code and error say why.
        }
    }

    /// <summary>
    /// After the helper exits, its output is read to the end. Pipes that every writer has closed end once read, so their readers are awaited
    /// however late a busy thread pool runs them; cutting them off would lose output already written, such as an error a result depends on.
    /// A pipe that a detached child still holds open is read only for <paramref name="window"/> more.
    /// </summary>
    internal static async Task ReadToEndAfterExitAsync( Task drains, Func<bool> ended, CancellationTokenSource stop, TimeSpan window,
        TimeProvider? time, CancellationToken deadline )
    {
        try
        {
            await WithinAsync( drains, window, time )
                .ConfigureAwait( false );

            // Closed pipes must be fully read. Inherited open pipes retain their bounded, best-effort drain policy.
            if ( ended( ) )
            {
                deadline.ThrowIfCancellationRequested( );
            }

            return;
        }
        catch ( TimeoutException ) when ( ended( ) )
        {
            // Everything the helper wrote is waiting in the pipes; only their readers have not finished.
        }
        catch ( TimeoutException )
        {
            stop.Cancel( );

            return;
        }

        await drains
            .WaitAsync( deadline )
            .ConfigureAwait( false );

        deadline.ThrowIfCancellationRequested( );
    }

    /// <summary>
    /// Reads at most <paramref name="maximum"/> bytes into pooled chunks and returns them as one array of exactly that length, so a large
    /// output, such as a pasted image, leaves one array behind rather than a growing buffer's doublings and the copy that trims it.
    /// </summary>
    internal static async Task<byte[]> DrainAsync( Stream stream, int maximum, CancellationToken stop, Action? overflow = null,
        Action<ReadOnlyMemory<byte>>? received = null )
    {
        var chunks = new List<byte[]>( );
        var kept = 0;
        var filled = DrainChunkBytes;
        try
        {
            while ( true )
            {
                if ( filled == DrainChunkBytes )
                {
                    chunks.Add( ArrayPool<byte>.Shared.Rent( DrainChunkBytes ) );
                    filled = 0;
                }

                var chunk = chunks[^1];
                var read = await stream
                    .ReadAsync( chunk.AsMemory( filled, DrainChunkBytes - filled ), stop )
                    .ConfigureAwait( false );

                if ( read == 0 )
                {
                    break;
                }

                var take = Math.Min( read, maximum - kept );
                received?.Invoke( chunk.AsMemory( filled, take ) );
                filled += take;
                kept += take;
                if ( take != read && overflow is not null )
                {
                    overflow( );

                    break;
                }
            }
        }
        catch ( Exception error ) when ( error is IOException or OperationCanceledException )
        {
            // Keep bounded diagnostic/output bytes already received; the run result carries the failure.
        }

        return Joined( chunks, kept );
    }

    /// <summary>The first <paramref name="length"/> bytes of the chunks as one array, returning the chunks to the pool.</summary>
    private static byte[] Joined( List<byte[]> chunks, int length )
    {
        var joined = GC.AllocateUninitializedArray<byte>( length );
        var offset = 0;
        foreach ( var chunk in chunks )
        {
            var count = Math.Min( DrainChunkBytes, length - offset );
            chunk
                .AsSpan( 0, count )
                .CopyTo( joined.AsSpan( offset ) );

            offset += count;
            ArrayPool<byte>.Shared.Return( chunk );
        }

        return joined;
    }

    private static ProcessStartInfo StartInfo( string executable, IReadOnlyList<string> arguments,
        IReadOnlyDictionary<string, string?>? environment, ProcessLimits limits )
    {
        var start = new ProcessStartInfo( executable )
        {
            UseShellExecute = false,
            CreateNoWindow = limits.CreateNoWindow,
            WorkingDirectory = limits.WorkingDirectory ?? "",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true
        };

        ApplyLifetime( start, limits.Lifetime );

        foreach ( var argument in arguments )
        {
            start.ArgumentList.Add( argument );
        }

        foreach ( var pair in environment ?? new Dictionary<string, string?>( ) )
        {
            if ( pair.Value is null )
            {
                start.Environment.Remove( pair.Key );
            }
            else
            {
                start.Environment[pair.Key] = pair.Value;
            }
        }

        return start;
    }

    private static void ApplyLifetime( ProcessStartInfo start, ChildLifetime lifetime )
    {
        if ( lifetime == ChildLifetime.SurviveParent )
        {
            return;
        }

        if ( OperatingSystem.IsLinux( ) || OperatingSystem.IsWindows( ) || OperatingSystem.IsAndroid( ) )
        {
            start.KillOnParentExit = true;

            return;
        }

        throw new PlatformNotSupportedException( "Owned helpers require parent-exit termination on this platform." );
    }

    private static async Task<bool> WriteAsync( Stream writer, ReadOnlyMemory<byte> bytes, CancellationToken stop, bool close )
    {
        try
        {
            await writer
                .WriteAsync( bytes, stop )
                .ConfigureAwait( false );

            await writer
                .FlushAsync( stop )
                .ConfigureAwait( false );

            return true;
        }
        catch ( Exception error ) when ( error is IOException or OperationCanceledException )
        {
            return false;
        }
        finally
        {
            if ( close )
            {
                writer.Dispose( );
            }
        }
    }

    private static async Task StopAsync( Process process )
    {
        try
        {
            if ( !process.HasExited )
            {
                process.Kill( entireProcessTree: true );
            }
        }
        catch ( Exception error ) when ( error is InvalidOperationException or Win32Exception )
        {
            // Concurrent exit already retired the process.
        }

        await process
            .WaitForExitAsync( CancellationToken.None )
            .ConfigureAwait( false );
    }
}

file static class StartErrors
{
    internal const int FileNotFound = 2;

    internal const int PathNotFound = 3;
}
