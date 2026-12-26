using System.Net.Sockets;
using System.Runtime.Versioning;
using SharpMarker.Config.Storage;
using SharpMarker.Services;

namespace SharpMarker.Services.Tests;

[SupportedOSPlatform( "linux" )]
public sealed class DaemonTests
{
    [Fact]
    [Trait( "Category", "Linux" )]
    public void AnUnconnectedSocketCannotAuthenticateAsALocalControlPeer( )
    {
        using var socket = new Socket( AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified );
        Assert.False( LocalSocketPeer.SameUser( socket ) );
    }

    [Theory]
    [InlineData( DaemonControl.Show )]
    [InlineData( DaemonControl.Toggle )]
    [InlineData( DaemonControl.Stop )]
    [InlineData( DaemonControl.ToggleFrozen )]
    [InlineData( DaemonControl.TogglePassthrough )]
    [Trait( "Category", "Linux" )]
    public void OneByteControlsReachOnlyThePrivateDaemonHolder( DaemonControl command )
    {
        var root = Directory.CreateTempSubdirectory( "sm-daemon-controls-" );
        try
        {
            using var holder = DaemonInstance.TryAcquire( root.FullName, daemon: true );
            var requests = new System.Collections.Concurrent.ConcurrentQueue<DaemonControl>( );
            holder!.RegisterControls( requests.Enqueue );
            using ( var unknown = new Socket( AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified ) )
            {
                unknown.ReceiveTimeout = 2000;
                unknown.Connect( new UnixDomainSocketEndPoint( Path.Combine( root.FullName, "activation.sock" ) ) );
                unknown.Send( new byte[] { 255 } );
                Assert.Equal( 0, unknown.Receive( new byte[1] ) );
            }

            Assert.True( DaemonInstance.RequestControl( root.FullName, command ) );
            Assert.Equal( command, Assert.Single( requests ) );
            Assert.Equal( UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode( Path.Combine( root.FullName, "activation.sock" ) ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Theory]
    [InlineData( DaemonControl.Toggle )]
    [InlineData( DaemonControl.Stop )]
    [Trait( "Category", "Linux" )]
    public void ControlClientsCannotToggleOrStopAnActiveInstance( DaemonControl command )
    {
        var root = Directory.CreateTempSubdirectory( "sm-active-controls-" );
        try
        {
            using var holder = DaemonInstance.TryAcquire( root.FullName, daemon: false );
            var requests = new System.Collections.Concurrent.ConcurrentQueue<DaemonControl>( );
            holder!.RegisterControls( requests.Enqueue );
            var error = Assert.Throws<DaemonControlRefusedException>( ( ) => DaemonInstance.RequestControl( root.FullName, command ) );

            Assert.Equal( DaemonControlRefusal.ActiveOnly, error.Refusal );
            Assert.Empty( requests );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Theory]
    [InlineData( "missing profile" )]
    [InlineData( "empty profile" )]
    [InlineData( "released lock" )]
    [InlineData( "stale socket" )]
    [Trait( "Category", "Linux" )]
    public void ControlRequestsWithoutAProfileHolderReportNotRunningAtOnce( string profile )
    {
        var root = Directory.CreateTempSubdirectory( "sm-not-running-" );
        try
        {
            var directory = Path.Combine( root.FullName, "profile" );
            if ( profile != "missing profile" )
            {
                Directory.CreateDirectory( directory );
            }

            if ( profile is "released lock" or "stale socket" )
            {
                DaemonInstance.TryAcquire( directory, daemon: true )!.Dispose( );
            }

            if ( profile == "stale socket" )
            {
                // A crashed holder leaves its endpoint file behind with nobody listening.
                using var stale = new Socket( AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified );
                stale.Bind( new UnixDomainSocketEndPoint( Path.Combine( directory, "activation.sock" ) ) );
            }

            var clock = System.Diagnostics.Stopwatch.StartNew( );
            var delivered = DaemonInstance.RequestControl( directory, DaemonControl.Toggle );

            Assert.False( delivered );
            Assert.True( clock.Elapsed < TimeSpan.FromSeconds( 1 ), "Not running must not wait for the 3-second answer budget: " + clock.Elapsed );
            Assert.Equal( profile != "missing profile", Directory.Exists( directory ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void AHolderThatHasNotPublishedItsEndpointIsNotReportedAsStopped( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-starting-holder-" );
        try
        {
            using var holder = DaemonInstance.Acquire( root.FullName );

            var error = Assert.Throws<InvalidOperationException>( ( ) =>
                DaemonInstance.RequestControl( root.FullName, DaemonControl.Stop, 0, null, waiting: null, startupBudget: TimeSpan.FromMilliseconds( 200 ) ) );

            Assert.Contains( "did not answer", error.Message );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task AForwardedLaunchTakesTheLockWhenTheHolderLeavesWithoutAnswering( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-activation-leave-" );
        try
        {
            var held = NativeFiles.TryLock( Path.Combine( root.FullName, "daemon.lock" ) );
            Assert.NotNull( held );

            // Release after the launch's 2-second lock retry gives up, within its 3-second request budget.
            var release = Task.Run( async ( ) =>
            {
                await Task.Delay( 2500, TestContext.Current.CancellationToken );
                held.Dispose( );
            }, TestContext.Current.CancellationToken );

            using var next = DaemonInstance.AcquireOrActivate( root.FullName, daemon: true, active: true );
            await release;

            Assert.NotNull( next );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void TheLockProbeSeesAHolderWithoutCreatingOrKeepingTheLock( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-lock-probe-" );
        try
        {
            var path = Path.Combine( root.FullName, "daemon.lock" );
            Assert.False( NativeFiles.IsLocked( path ) );
            Assert.False( File.Exists( path ) );

            using ( NativeFiles.TryLock( path ) )
            {
                Assert.True( NativeFiles.IsLocked( path ) );
            }

            Assert.False( NativeFiles.IsLocked( path ) );
            using var next = NativeFiles.TryLock( path );
            Assert.NotNull( next );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public void AnExistingOwnedStateDirectoryIsTightenedBeforePublishingTheSocket( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-activation-mode-" );
        try
        {
            File.SetUnixFileMode( root.FullName,
                UnixFileMode.UserRead |
                UnixFileMode.UserWrite |
                UnixFileMode.UserExecute |
                UnixFileMode.GroupRead |
                UnixFileMode.GroupExecute |
                UnixFileMode.OtherRead |
                UnixFileMode.OtherExecute );

            using var holder = DaemonInstance.TryAcquire( root.FullName, daemon: true );
            Assert.Equal( UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode( root.FullName ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public void AnUnexpectedActivationFailureIsNeverResentAndDoesNotEndTheAcceptLoop( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-activation-retry-" );
        try
        {
            using var holder = DaemonInstance.TryAcquire( root.FullName, daemon: true );
            Assert.NotNull( holder );
            var requests = 0;
            var failures = new System.Collections.Concurrent.ConcurrentQueue<Exception>( );
            holder.RegisterControls( _ =>
            {
                if ( Interlocked.Increment( ref requests ) == 1 )
                {
                    throw new IOException( "Injected activation failure" );
                }
            }, failures.Enqueue );

            // A request that was written is never sent again: a resent toggle or hold could act twice.
            Assert.Throws<InvalidOperationException>( ( ) => DaemonInstance.RequestShow( root.FullName ) );
            Assert.Equal( 1, Volatile.Read( ref requests ) );
            Assert.True( DaemonInstance.RequestShow( root.FullName ) );
            Assert.Equal( 2, Volatile.Read( ref requests ) );
            Assert.IsType<IOException>( Assert.Single( failures ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task AnExitingHolderBetweenLockAndActivationAllowsOneLockRetry( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-activation-exit-" );
        DaemonInstance? holder = null;
        try
        {
            holder = DaemonInstance.TryAcquire( root.FullName, daemon: true );
            Assert.NotNull( holder );
            var old = holder;
            var release = Task.Run( async ( ) =>
            {
                await Task.Delay( 250, TestContext.Current.CancellationToken );
                old.Dispose( );
            }, TestContext.Current.CancellationToken );

            using var next = DaemonInstance.AcquireOrActivate( root.FullName, daemon: true, active: true );
            await release;
            holder = null;
            Assert.NotNull( next );
            var shows = 0;
            next.RegisterControls( _ => Interlocked.Increment( ref shows ) );
            Assert.True( DaemonInstance.RequestShow( root.FullName ) );
            Assert.Equal( 1, Volatile.Read( ref shows ) );
        }
        finally
        {
            holder?.Dispose( );
            root.Delete( true );
        }
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public void AnUnrelatedSymlinkTargetIsNeverChmoddedForStateStorage( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-unrelated-link-" );
        try
        {
            var target = Directory.CreateDirectory( Path.Combine( root.FullName, "documents" ) );
            var mode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead;
            File.SetUnixFileMode( target.FullName, mode );
            var link = Path.Combine( root.FullName, "linked" );
            Directory.CreateSymbolicLink( link, target.FullName );
            using var daemon = DaemonInstance.TryAcquire( link, daemon: true );
            Assert.NotNull( daemon );
            Assert.Equal( mode, File.GetUnixFileMode( target.FullName ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public void AUserOwnedStateDirectorySymlinkIsAcceptedAndMadePrivate( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-activation-link-" );
        try
        {
            var target = Directory.CreateDirectory( Path.Combine( root.FullName, "wayscriber" ) );
            var mode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead;
            File.SetUnixFileMode( target.FullName, mode );
            var link = Path.Combine( root.FullName, "linked" );
            Directory.CreateSymbolicLink( link, target.FullName );
            using var daemon = DaemonInstance.TryAcquire( link, daemon: true );
            Assert.NotNull( daemon );
            Assert.Equal( UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode( target.FullName ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public void ActivationSupportsLongStateProfilePathsIncludingMultibyteNames( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-daemon-long-control-" );
        try
        {
            var path = Path.Combine( root.FullName, new string( 'x', 90 ), "测试-profile" );
            Assert.True( System.Text.Encoding.UTF8.GetByteCount( path ) > 108 );
            using var holder = DaemonInstance.TryAcquire( path, daemon: true );
            Assert.NotNull( holder );
            var calls = 0;
            holder.RegisterControls( _ => Interlocked.Increment( ref calls ) );
            Assert.True( DaemonInstance.RequestShow( path ) );
            Assert.Equal( 1, Volatile.Read( ref calls ) );
            Assert.Equal( UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode( Path.Combine( path, "activation.sock" ) ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public void ActivationAddressesTheLiveDaemonSocketWithoutAToggleOrPidFile( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-daemon-control-" );
        try
        {
            using var holder = DaemonInstance.TryAcquire( root.FullName, daemon: true );
            Assert.NotNull( holder );
            var requests = 0;
            holder.RegisterControls( _ => Interlocked.Increment( ref requests ) );
            Assert.True( DaemonInstance.RequestShow( root.FullName ) );
            Assert.True( DaemonInstance.RequestShow( root.FullName ) );
            Assert.Equal( 2, Volatile.Read( ref requests ) );
            Assert.Null( DaemonInstance.TryAcquire( root.FullName, daemon: true ) );
            Assert.Equal( UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode( Path.Combine( root.FullName, "activation.sock" ) ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task FailingActivationRequestsAreRateLimitedButTheListenerKeepsAccepting( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-activation-failure-" );
        try
        {
            using var holder = DaemonInstance.TryAcquire( root.FullName, daemon: true );
            Assert.NotNull( holder );
            var requests = 0;
            var reports = 0;
            holder.RegisterControls( _ =>
            {
                Interlocked.Increment( ref requests );

                throw new IOException( "Injected activation failure" );
            }, _ => Interlocked.Increment( ref reports ) );

            for ( var attempt = 0; attempt < 5; attempt++ )
            {
                using var client = new Socket( AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified );
                await client.ConnectAsync( new UnixDomainSocketEndPoint( Path.Combine( root.FullName, "activation.sock" ) ),
                    TestContext.Current.CancellationToken );

                await client.SendAsync( new byte[] { ( byte ) 'S' }, SocketFlags.None, TestContext.Current.CancellationToken );
                Assert.Equal( 0, await client.ReceiveAsync( new byte[1], SocketFlags.None, TestContext.Current.CancellationToken ) );
            }

            Assert.Equal( 5, Volatile.Read( ref requests ) );
            Assert.Equal( 1, Volatile.Read( ref reports ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public void AnActiveHolderReturnsAnAccurateRefusalAndCannotBeSignaledByTheControlClient( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-active-control-" );
        try
        {
            using var holder = DaemonInstance.TryAcquire( root.FullName, daemon: false );
            Assert.NotNull( holder );
            holder.RegisterControls( _ => throw new InvalidOperationException( "An active holder must never receive a daemon activation" ) );
            var failure = Assert.Throws<DaemonControlRefusedException>( ( ) => DaemonInstance.RequestShow( root.FullName ) );
            Assert.Equal( DaemonControlRefusal.ActiveOnly, failure.Refusal );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    [Trait( "Category", "Unix" )]
    public void ProfileLockRefusesAnotherDaemonAndIsReleasedAfterDisposal( )
    {
        var directory = Directory.CreateTempSubdirectory( "sm-next-daemon-" );
        try
        {
            using ( var first = DaemonInstance.Acquire( directory.FullName ) )
            {
                Assert.Throws<InvalidOperationException>( ( ) => DaemonInstance.Acquire( directory.FullName ) );
            }

            using var next = DaemonInstance.Acquire( directory.FullName );
            Assert.Equal( UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode( Path.Combine( directory.FullName, "daemon.lock" ) ) );
        }
        finally
        {
            directory.Delete( true );
        }
    }

    [Theory]
    [InlineData( "SIGTERM" )]
    [InlineData( "SIGINT" )]
    [InlineData( "1" )]
    [InlineData( "SIG1" )]
    [InlineData( "9" )]
    [InlineData( "19" )]
    [InlineData( "0" )]
    [InlineData( "unknown" )]
    public void UnsafeActivationSignalsAreRejectedBeforeRegistration( string name ) =>
        Assert.Throws<ArgumentException>( ( ) => DaemonSignals.RegisterActivation( name, ( ) => throw new Exception( "Must not activate" ) ) );
}
