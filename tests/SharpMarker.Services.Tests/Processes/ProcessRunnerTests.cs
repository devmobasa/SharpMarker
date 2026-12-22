using SharpMarker.Services.Processes;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
[Collection( "Asset descriptor capacity" )]
public sealed class ProcessRunnerTests
{
    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task InteractiveHelpersKeepTheLivenessPipeOpenUntilCancellation( )
    {
        using var tool = new StandInTool( "printf 'ready\\n'\nread line || printf 'eof'\n" );
        using var stop = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        var ready = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var task = new ProcessRunner( ).RunAsync( tool.Path, [],
            new( TimeSpan.FromSeconds( 3 ), HoldInputOpen: true, StartupDeadline: TimeSpan.FromSeconds( 1 ) ), input: ReadOnlyMemory<byte>.Empty,
            cancellationToken: stop.Token, ready: bytes =>
            {
                if ( System
                    .Text.Encoding.UTF8.GetString( bytes.Span )
                    .Contains( "ready", StringComparison.Ordinal ) )
                {
                    ready.TrySetResult( );

                    return true;
                }

                return false;
            } );

        var first = await Task
            .WhenAny( task, ready.Task )
            .WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );

        Assert.Same( ready.Task, first );
        stop.Cancel( );
        var result = await task;
        Assert.Equal( ProcessFailure.Canceled, result.Failure );
        Assert.DoesNotContain( "eof", result.Text );
    }

    /// <summary>
    /// A helper given no input reads the end of it at once and never holds this process's own input. A helper once inherited it, and ffmpeg
    /// started from a background job of a terminal stopped the whole application when it changed the terminal's mode.
    /// </summary>
    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task AHelperGivenNoInputReadsItsEndAndNeverSharesThisProcessesInput( )
    {
        using var tool = new StandInTool( "readlink /proc/self/fd/0\ncat\nprintf 'ended'\n" );

        var result = await new ProcessRunner( ).RunAsync( tool.Path, [], new( TimeSpan.FromSeconds( 30 ) ),
            cancellationToken: TestContext.Current.CancellationToken );

        Assert.True( result.Success, result.Failure + ": " + result.Error );
        var lines = result.Text.Split( '\n' );
        Assert.Equal( 2, lines.Length );
        Assert.StartsWith( "pipe:", lines[0] );
        Assert.NotEqual( new FileInfo( "/proc/self/fd/0" ).LinkTarget, lines[0] );
        Assert.Equal( "ended", lines[1] );
    }

    [Theory]
    [InlineData( 0 )]
    [InlineData( 7 )]
    [Trait( "Category", "Linux" )]
    public async Task AHelperThatClosesInputBeforeReadingReturnsItsExitWithoutThrowing( int exitCode )
    {
        using var tool = new StandInTool( "exec 0<&-\nexit " + exitCode + "\n" );
        var result = await new ProcessRunner( ).RunAsync( tool.Path, [], new( TimeSpan.FromSeconds( 3 ) ), new byte[1024 * 1024],
            TestContext.Current.CancellationToken );

        Assert.Equal( exitCode, result.ExitCode );
        Assert.Equal( exitCode == 0 ? ProcessFailure.Input : null, result.Failure );
        Assert.False( result.Success );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task NoisyErrorPipeIsDrainedWhileOutputAndNonzeroExitArePreserved( )
    {
        using var tool = new StandInTool( "head -c 1000000 /dev/zero >&2\nprintf 'ready'\nexit 7\n" );
        var result = await new ProcessRunner( ).RunAsync( tool.Path, [], new( TimeSpan.FromSeconds( 3 ), ErrorBytes: 128 ),
            cancellationToken: TestContext.Current.CancellationToken );

        Assert.Null( result.Failure );
        Assert.Equal( 7, result.ExitCode );
        Assert.Equal( "ready", result.Text );
        Assert.Equal( 128, result.Error.Length );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task OutputCapStopsAnInfiniteProducer( )
    {
        using var tool = new StandInTool( "exec cat /dev/zero\n" );
        var result = await new ProcessRunner( ).RunAsync( tool.Path, [], new( TimeSpan.FromSeconds( 3 ), OutputBytes: 8192 ),
            cancellationToken: TestContext.Current.CancellationToken );

        Assert.Equal( ProcessFailure.OutputLimit, result.Failure );
        Assert.Equal( 8192, result.Output.Length );
    }

    [Theory]
    [InlineData( false, 3000 )]
    [InlineData( false, 350 )]
    [InlineData( true, 350 )]
    [Trait( "Category", "Linux" )]
    public async Task ExitedHelperDoesNotWaitForInheritedPipes( bool detached, int deadlineMilliseconds )
    {
        using var tool = new StandInTool( "sleep 60 &\necho $! > \"$0.pid\"\nprintf 'ready'\nexit 0\n" );
        try
        {
            var result = await new ProcessRunner( ).RunAsync( tool.Path, [],
                new( TimeSpan.FromMilliseconds( deadlineMilliseconds ), DetachedAfterSuccess: detached ),
                cancellationToken: TestContext.Current.CancellationToken );

            Assert.True( result.Success, result.Failure + ": " + result.Error );
        }
        finally
        {
            KillRecordedChild( tool.Path + ".pid" );
        }
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    [Trait( "Category", "Linux" )]
    public async Task TimeoutAndCancellationStopTheParentAndItsRunningChild( bool cancel )
    {
        using var tool = new StandInTool( "sleep 60 &\necho $$ $!\nwait\n" );
        using var stop = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        if ( cancel )
        {
            stop.CancelAfter( 200 );
        }

        var result = await new ProcessRunner( ).RunAsync( tool.Path, [], new( TimeSpan.FromMilliseconds( cancel ? 3000 : 200 ) ),
            cancellationToken: stop.Token );

        Assert.Equal( cancel ? ProcessFailure.Canceled : ProcessFailure.Timeout, result.Failure );
        var pids = result
            .Text.Trim( )
            .Split( ' ' )
            .Select( int.Parse )
            .ToArray( );

        Assert.Equal( 2, pids.Length );
        Assert.False( Directory.Exists( "/proc/" + pids[0] ) );
        var childStatus = "/proc/" + pids[1] + "/status";

        // SIGKILL is delivered asynchronously to descendants. A scheduled child can still
        // report running briefly after the parent has been reaped; it must retire promptly.
        var retirement = System.Diagnostics.Stopwatch.StartNew( );
        string? status = null;
        while ( retirement.Elapsed < TimeSpan.FromSeconds( 2 ) )
        {
            status = ReadChildStatus( ( ) => File.ReadAllText( childStatus ) );

            if ( status is null || status.Contains( "Z (zombie)", StringComparison.Ordinal ) )
            {
                break;
            }

            await Task.Delay( 10, TestContext.Current.CancellationToken );
        }

        Assert.True( status is null || status.Contains( "Z (zombie)", StringComparison.Ordinal ), status );
    }

    [Theory]
    [InlineData( 2 )]
    [InlineData( 3 )]
    public void AChildDisappearingDuringTheProcReadCountsAsRetired( int errorCode )
    {
        var error = new IOException( "The process disappeared during status read", unchecked(( int ) 0x80070000) | errorCode );
        Assert.Null( ReadChildStatus( ( ) => throw error ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task AReapedProcessHasNoStatusEvenThroughAnAlreadyOpenedProcFile( )
    {
        using var child = System.Diagnostics.Process.Start( new System.Diagnostics.ProcessStartInfo( "/bin/sleep", "60" ) { UseShellExecute = false } )!;
        try
        {
            using var status = File.OpenRead( "/proc/" + child.Id + "/status" );
            child.Kill( );
            await child.WaitForExitAsync( TestContext.Current.CancellationToken );
            using var reader = new StreamReader( status );
            Assert.Null( ReadChildStatus( reader.ReadToEnd ) );
        }
        finally
        {
            if ( !child.HasExited )
            {
                child.Kill( );
                await child.WaitForExitAsync( TestContext.Current.CancellationToken );
            }
        }
    }

    [Fact]
    public void UnrelatedStatusReadErrorsAreNeverHidden( )
    {
        var error = new IOException( "Unrelated I/O failure", unchecked(( int ) 0x80070005) );
        Assert.Same( error, Assert.Throws<IOException>( ( ) => ReadChildStatus( ( ) => throw error ) ) );
    }

    private static string? ReadChildStatus( Func<string> read )
    {
        try
        {
            return read( );
        }
        catch ( FileNotFoundException )
        {
            return null;
        }
        catch ( DirectoryNotFoundException )
        {
            return null;
        }
        catch ( IOException error ) when ( (error.HResult & 0xffff) is 2 or 3 )
        {
            // ENOENT / ESRCH can occur after opening procfs but before reading it.
            return null;
        }
    }

    [Theory]
    [InlineData( "success" )]
    [InlineData( "timeout" )]
    [InlineData( "cancel" )]
    [InlineData( "cap" )]
    [Trait( "Category", "Linux" )]
    public async Task FiftyRunsLeaveNoNewRedirectedPipes( string mode )
    {
        using var tool = new StandInTool( mode switch
        {
            "success" => "cat\necho note >&2\n",
            "cap" => "exec cat /dev/zero\n",
            _ => "exec sleep 60\n"
        } );

        var runner = new ProcessRunner( );
        var expected = mode switch
        {
            "timeout" => ProcessFailure.Timeout,
            "cancel" => ProcessFailure.Canceled,
            "cap" => ProcessFailure.OutputLimit,
            _ => ( ProcessFailure? ) null
        };

        async Task Run( )
        {
            using var stop = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
            if ( mode == "cancel" )
            {
                stop.CancelAfter( 30 );
            }

            var result = await runner.RunAsync( tool.Path, [], new( TimeSpan.FromMilliseconds( mode == "timeout" ? 30 : 3000 ), OutputBytes: 4096 ),
                "payload"u8.ToArray( ), stop.Token );

            Assert.Equal( expected, result.Failure );
            if ( mode == "success" )
            {
                Assert.Equal( "payload", result.Text );
            }
        }

        for ( var run = 0; run < 3; run++ )
        {
            await Run( );
        }

        var before = PipeIdentities( );
        for ( var run = 0; run < 50; run++ )
        {
            await Run( );
        }

        Assert.Empty( PipeIdentities( )
            .Except( before ) );
    }

    private static HashSet<string> PipeIdentities( ) => Directory
        .GetFiles( "/proc/self/fd" )
        .Select( path => new FileInfo( path ).LinkTarget )
        .Where( target => target?.StartsWith( "pipe:", StringComparison.Ordinal ) == true )
        .Select( target => target! )
        .ToHashSet( StringComparer.Ordinal );

    private static void KillRecordedChild( string path )
    {
        if ( File.Exists( path ) )
        {
            using var child = System.Diagnostics.Process.GetProcessById( int.Parse( File
                .ReadAllText( path )
                .Trim( ) ) );

            child.Kill( );
        }
    }
}
