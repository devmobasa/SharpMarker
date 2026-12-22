using System.Diagnostics;
using System.IO.Pipes;
using SharpMarker.Services.Processes;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

/// <summary>What the runner reads after a helper exits: everything in pipes that have ended, however late their readers run.</summary>
[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
public sealed class ProcessRunnerExitTests
{
    /// <summary>A busy thread pool can leave the readers unrun past the window; output the helper already wrote must still arrive.</summary>
    [Fact]
    public async Task EndedPipesAreReadToTheEndHoweverLateTheirReadersRun( )
    {
        var drains = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        using var stop = new CancellationTokenSource( );

        var waiting = ProcessRunner.ReadToEndAfterExitAsync( drains.Task, ( ) => true, stop, TimeSpan.Zero, null, TestContext.Current.CancellationToken );

        Assert.False( waiting.IsCompleted );
        Assert.False( stop.IsCancellationRequested );
        drains.SetResult( );
        await waiting;
        Assert.False( stop.IsCancellationRequested );
    }

    [Fact]
    public async Task APipeADetachedChildHoldsOpenIsReadOnlyForTheWindow( )
    {
        var drains = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        using var stop = new CancellationTokenSource( );

        await ProcessRunner.ReadToEndAfterExitAsync( drains.Task, ( ) => false, stop, TimeSpan.Zero, null, TestContext.Current.CancellationToken );

        Assert.True( stop.IsCancellationRequested );
        Assert.False( drains.Task.IsCompleted );
    }

    [Fact]
    public async Task AfterTheDeadlineEndedPipesStopBeingAwaited( )
    {
        var drains = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        using var stop = new CancellationTokenSource( );
        using var deadline = new CancellationTokenSource( );

        var waiting = ProcessRunner.ReadToEndAfterExitAsync( drains.Task, ( ) => true, stop, TimeSpan.Zero, null, deadline.Token );
        deadline.Cancel( );

        await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => waiting );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task CompletedDrainsCannotHideAnExpiredDeadline( bool expireWhileDraining )
    {
        var drains = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        using var stop = new CancellationTokenSource( );
        using var deadline = new CancellationTokenSource( );
        if ( !expireWhileDraining )
        {
            deadline.Cancel( );
            drains.SetResult( );
        }

        var waiting = ProcessRunner.ReadToEndAfterExitAsync( drains.Task, ( ) => true, stop, Timeout.InfiniteTimeSpan, null, deadline.Token );
        if ( expireWhileDraining )
        {
            deadline.Cancel( );
            drains.SetResult( );
        }

        await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => waiting );
    }

    [Fact]
    [Trait( "Category", "Unix" )]
    public void APipeHasEndedOnceEveryWriterClosesItEvenWithBytesUnread( )
    {
        using var writer = new AnonymousPipeServerStream( PipeDirection.Out, HandleInheritability.None );
        using var reader = new AnonymousPipeClientStream( PipeDirection.In, writer.ClientSafePipeHandle );
        writer.Write( "unread"u8 );

        Assert.False( PipeEnds.AllWritersClosed( reader ) );
        writer.Dispose( );
        Assert.True( Ended( reader ) );

        var buffer = new byte[16];
        Assert.Equal( 6, reader.Read( buffer ) );
        Assert.Equal( 0, reader.Read( buffer ) );
        Assert.False( PipeEnds.AllWritersClosed( Stream.Null ) );
    }

    /// <summary>The probe reads the helper's real pipes, so the runner's own streams must be pipes for it to see their end.</summary>
    [Fact]
    [Trait( "Category", "Unix" )]
    public async Task AnExitedHelpersOutputPipeHasEndedWithItsBytesStillUnread( )
    {
        using var tool = new StandInTool( "printf 'written before exit'\n" );
        using var child = Process.Start( new ProcessStartInfo( tool.Path ) { RedirectStandardOutput = true, UseShellExecute = false } )!;
        await child.WaitForExitAsync( TestContext.Current.CancellationToken );

        Assert.IsAssignableFrom<PipeStream>( child.StandardOutput.BaseStream );
        Assert.True( Ended( child.StandardOutput.BaseStream ) );
        Assert.Equal( "written before exit", await child.StandardOutput.ReadToEndAsync( TestContext.Current.CancellationToken ) );
    }

    /// <summary>
    /// Whether the pipe ends within two seconds. A child that another test forks at that moment holds every descriptor of this process, the
    /// close-on-exec ones too, until it execs; the write end has ended for good once it has.
    /// </summary>
    private static bool Ended( Stream pipe ) => SpinWait.SpinUntil( ( ) => PipeEnds.AllWritersClosed( pipe ), TimeSpan.FromSeconds( 2 ) );
}
