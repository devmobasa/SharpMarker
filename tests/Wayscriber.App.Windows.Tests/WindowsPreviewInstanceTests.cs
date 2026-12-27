using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO.Pipes;
using Wayscriber.Config.Storage;

namespace Wayscriber.App.Windows.Tests;

public sealed class WindowsPreviewInstanceTests
{
    [Fact]
    public void ScopeIncludesTheUserAndWindowsSessionAndIgnoresPathCase( )
    {
        const string profile = @"C:\profiles\alpha";
        const string userSid = "S-1-5-21-1-2-3-1001";
        var scope = PreviewInstanceScope.Create( profile, userSid, 1 );

        Assert.Equal( scope.PipeName, PreviewInstanceScope.Create( profile.ToUpperInvariant( ), userSid, 1 ).PipeName );
        Assert.NotEqual( scope.PipeName, PreviewInstanceScope.Create( profile, "S-1-5-21-1-2-3-1002", 1 ).PipeName );
        Assert.NotEqual( scope.PipeName, PreviewInstanceScope.Create( profile, userSid, 2 ).PipeName );
        Assert.NotEqual( scope.PipeName, PreviewInstanceScope.Create( @"C:\profiles\beta", userSid, 1 ).PipeName );
    }

    [Fact]
    public void ActivationProtocolValuesStayBackwardCompatible( )
    {
        Assert.Equal( ( byte ) 0, ( byte ) PreviewActivation.Present );
        Assert.Equal( ( byte ) 1, ( byte ) PreviewActivation.ShowControls );
        Assert.Equal( ( byte ) 2, ( byte ) PreviewActivation.OpenSettings );
        Assert.Equal( ( byte ) 3, ( byte ) PreviewActivation.ShowDrawing );
    }

    [Fact]
    public async Task DuplicateLaunchesDeliverExplicitRequestsAndLeaveBackgroundQuiet( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "Windows profile ownership uses native file leases and named pipes." );
        using var profiles = new TestProfile( );
        var scope = profiles.Scope;
        var stop = TestContext.Current.CancellationToken;
        using var owner = Assert.IsType<WindowsPreviewInstance>( await WindowsPreviewInstance.JoinAsync( scope, PreviewActivation.Present, stop ) );
        var requests = new ConcurrentQueue<PreviewActivation>( );
        _ = owner.StartAccepting( requests.Enqueue );

        // An explicit test profile is independent of the default owner.
        using var second = new TestProfile( );
        using var other = await WindowsPreviewInstance.JoinAsync( second.Scope, PreviewActivation.Present, stop );
        Assert.NotNull( other );
        var joins = await Task.WhenAll(
            WindowsPreviewInstance.JoinAsync( scope, PreviewActivation.ShowControls, stop ),
            WindowsPreviewInstance.JoinAsync( scope, PreviewActivation.OpenSettings, stop ),
            WindowsPreviewInstance.JoinAsync( scope, PreviewActivation.ShowDrawing, stop ),
            WindowsPreviewInstance.JoinAsync( scope, PreviewActivation.Present, stop ) );

        Assert.All( joins, result => Assert.Null( result ) );
        Assert.Equal( new[] { PreviewActivation.ShowControls, PreviewActivation.OpenSettings, PreviewActivation.ShowDrawing }, requests.Order( ) );
    }

    [Fact]
    public async Task ALauncherCanTakeOwnershipWhenThePreviousOwnerExitsBeforeServing( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "Windows profile ownership uses native file leases and named pipes." );
        using var profile = new TestProfile( );
        var stop = TestContext.Current.CancellationToken;
        var owner = Assert.IsType<WindowsPreviewInstance>( await WindowsPreviewInstance.JoinAsync( profile.Scope, PreviewActivation.Present, stop ) );
        Task<WindowsPreviewInstance?> next;
        try
        {
            next = WindowsPreviewInstance.JoinAsync( profile.Scope, PreviewActivation.ShowControls, stop );
            Assert.False( next.IsCompleted );
        }
        finally
        {
            owner.Dispose( );
        }

        using var replacement = await next;
        Assert.NotNull( replacement );
    }

    [Fact]
    public async Task AnIncompleteClientCannotBlockTheNextLaunch( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "Windows profile ownership uses native file leases and named pipes." );
        using var profile = new TestProfile( );
        var scope = profile.Scope;
        var stop = TestContext.Current.CancellationToken;
        using var owner = Assert.IsType<WindowsPreviewInstance>( await WindowsPreviewInstance.JoinAsync( scope, PreviewActivation.Present, stop ) );
        var activated = new TaskCompletionSource<PreviewActivation>( TaskCreationOptions.RunContinuationsAsynchronously );
        _ = owner.StartAccepting( request => activated.TrySetResult( request ) );
        using ( var client = new NamedPipeClientStream( ".", scope.PipeName, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly ) )
        {
            await client.ConnectAsync( stop );
            await client.WriteAsync( new byte[] { 1 }, stop );
            Assert.Null( await WindowsPreviewInstance.JoinAsync( scope, PreviewActivation.ShowControls, stop ) );
        }

        Assert.Equal( PreviewActivation.ShowControls, await activated.Task.WaitAsync( stop ) );
    }

    [Fact]
    public async Task AClientChecksTheSessionOfTheServerBeforeDelivery( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "Windows profile ownership uses native file leases and named pipes." );
        using var profile = new TestProfile( );
        var scope = profile.Scope;
        var stop = TestContext.Current.CancellationToken;
        using var owner = Assert.IsType<WindowsPreviewInstance>( await WindowsPreviewInstance.JoinAsync( scope, PreviewActivation.Present, stop ) );
        var requests = new ConcurrentQueue<PreviewActivation>( );
        _ = owner.StartAccepting( requests.Enqueue );
        using var limit = CancellationTokenSource.CreateLinkedTokenSource( stop );
        limit.CancelAfter( TimeSpan.FromMilliseconds( 500 ) );

        await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) =>
            WindowsPreviewInstance.JoinAsync( scope with { SessionId = uint.MaxValue }, PreviewActivation.ShowControls, limit.Token ) );
        Assert.Empty( requests );
        Assert.Null( await WindowsPreviewInstance.JoinAsync( scope, PreviewActivation.ShowControls, stop ) );
        Assert.Equal( PreviewActivation.ShowControls, Assert.Single( requests ) );
    }

    [Fact]
    public async Task AListenerWhosePipeCannotOpenYetTriesAgainUntilShutdown( )
    {
        var attempts = 0;
        var retried = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var lease = new TestLease( );
        var instance = new WindowsPreviewInstance( lease, PreviewInstanceScope.Create( @"C:\profiles\alpha", "S-1-5-21-1-2-3-1001", 1 ), ( ) =>
        {
            if ( ++attempts == Refusals )
            {
                retried.TrySetResult( );
            }

            // An earlier owner's instance can still be closing after a crash, and a pipe that another process holds refuses access.
            throw attempts % 2 == 1 ? new IOException( "All pipe instances are busy." ) : new UnauthorizedAccessException( "Access to the path is denied." );
        } );
        var serving = instance.StartAccepting( _ => { } );

        await Task.WhenAny( retried.Task, serving ).WaitAsync( TimeSpan.FromSeconds( 10 ), TestContext.Current.CancellationToken );
        Assert.False( serving.IsCompleted );
        instance.Dispose( );

        Assert.True( serving.IsCompletedSuccessfully );
        Assert.True( lease.Released );
    }

    [Fact]
    public async Task AListenerServesTheRequestOnThePipeItOpensAfterARefusal( )
    {
        Assert.SkipUnless( OperatingSystem.IsWindows( ), "Windows profile ownership uses native file leases and named pipes." );
        using var profile = new TestProfile( );
        var scope = profile.Scope;
        var stop = TestContext.Current.CancellationToken;
        var lease = NativeFiles.TryLockOnce( scope.LeasePath );
        Assert.NotNull( lease );
        var opened = 0;
        var refused = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        using var owner = new WindowsPreviewInstance( lease, scope, ( ) =>
        {
            if ( Interlocked.Increment( ref opened ) > 1 )
            {
                return new NamedPipeServerStream( scope.PipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly );
            }

            refused.TrySetResult( );

            throw new IOException( "All pipe instances are busy." );
        } );
        var requests = new ConcurrentQueue<PreviewActivation>( );
        var serving = owner.StartAccepting( requests.Enqueue );
        await refused.Task.WaitAsync( stop );

        Assert.Null( await WindowsPreviewInstance.JoinAsync( scope, PreviewActivation.ShowControls, stop ) );
        Assert.Equal( PreviewActivation.ShowControls, Assert.Single( requests ) );
        Assert.False( serving.IsCompleted );
    }

    [Fact]
    public async Task ALaunchForwardsItsRequestWithoutWaitingOutTheOwnersLease( )
    {
        var root = Directory.CreateTempSubdirectory( "wayscriber-preview-owner-" );
        try
        {
            var scope = PreviewInstanceScope.Create( root.FullName, "S-1-5-21-1-2-3-1001", 1 );
            using var owner = NativeFiles.TryLock( scope.LeasePath );
            Assert.NotNull( owner );
            var clock = Stopwatch.StartNew( );
            TimeSpan? forwarded = null;

            var joined = await WindowsPreviewInstance.JoinAsync( scope, _ =>
            {
                forwarded = clock.Elapsed;

                return Task.FromResult( true );
            }, TestContext.Current.CancellationToken );

            Assert.Null( joined );
            Assert.InRange( forwarded!.Value, TimeSpan.Zero, FileOperations.Durable.LockRetryBudget / 4 );
        }
        finally
        {
            root.Delete( recursive: true );
        }
    }

    private const int Refusals = 3;

    private sealed class TestLease : IDisposable
    {
        internal bool Released { get; private set; }

        public void Dispose( ) => Released = true;
    }

    private sealed class TestProfile : IDisposable
    {
        private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "wayscriber-preview-owner-" );

        internal PreviewInstanceScope Scope => PreviewInstanceScope.ForProfile( _root.FullName );

        public void Dispose( ) => _root.Delete( recursive: true );
    }
}
