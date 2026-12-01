using System.Reflection;
using System.Threading.Channels;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.TestSupport;

namespace SharpMarker.Config.Tests;

/// <summary>A folder whose watch came back is on probation; when it fails again in that time, it waits for its own retry.</summary>
[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
[Trait( "Category", "Linux" )]
public sealed class WatchProbationTests : IDisposable
{
    private const UnixFileMode Listable = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

    private const UnixFileMode Unlistable = UnixFileMode.UserWrite | UnixFileMode.UserExecute;

    private readonly string _root = Directory.CreateTempSubdirectory( "sm-watch-probation-" ).FullName;

    public void Dispose( ) => Directory.Delete( _root, recursive: true );

    /// <summary>
    /// The folder cannot be listed, so its watch fails; it is listed again and the retry watches it, on a five-second probation. Then the
    /// chain changes while the folder cannot be listed, so watching it again fails. The probation end was once kept: the worker waited for
    /// it instead of the two-second retry, and after it woke every millisecond, reading the settings each time, until the retry was due.
    /// </summary>
    [Fact]
    public async Task AFolderThatFailsAgainDuringItsProbationWaitsForItsRetry( )
    {
        Assert.SkipWhen( LinuxFileStatus.OfLink( _root )?.UserId == 0, "Root bypasses directory read permissions." );

        var folder = Directory.CreateDirectory( Path.Combine( _root, "folder" ) ).FullName;
        File.SetUnixFileMode( folder, Unlistable );
        try
        {
            var clock = new ManualTimeProvider( );
            var turns = new Turns( Path.Combine( folder, "config.json" ) );
            await using var watcher = new SettingsFileWatcher( turns.Paths, turns.PublishAsync, clock );
            turns.Watch( watcher );
            Assert.Equal( TimeSpan.FromSeconds( 1 ), await turns.NextAsync( ) );

            // The folder can be listed again, and its retry watches it on probation.
            File.SetUnixFileMode( folder, Listable );
            clock.Advance( TimeSpan.FromSeconds( 1 ) );
            Assert.Equal( TimeSpan.FromSeconds( 5 ), await turns.NextAsync( ) );

            // The chain changes while the folder cannot be listed: watching it again fails.
            File.SetUnixFileMode( folder, Unlistable );
            turns.ChangeStructure( );
            var afterChange = await turns.NextAsync( );

            // Past the old probation end, the next retry fails as well.
            clock.Advance( TimeSpan.FromSeconds( 5 ) );
            var afterProbation = await turns.NextAsync( );

            Assert.Equal( new[] { TimeSpan.FromSeconds( 2 ), TimeSpan.FromSeconds( 4 ) }, new[] { afterChange, afterProbation } );
        }
        finally
        {
            File.SetUnixFileMode( folder, Listable );
        }
    }

    /// <summary>
    /// Wakes the worker and reads, on the worker, the delay it waits next. Each subscription notes the turn asked for when it began, so a
    /// turn's answer comes from a subscription that saw every change made before it was asked for.
    /// </summary>
    private sealed class Turns( string target )
    {
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        private static readonly MethodInfo RetryDelay = typeof( SettingsFileWatcher ).GetMethod( "RetryDelay", Private )!;

        private static readonly FieldInfo Lost = typeof( SettingsFileWatcher ).GetField( "_lost", Private )!;

        private readonly TaskCompletionSource<SettingsFileWatcher> _watcher = new( TaskCreationOptions.RunContinuationsAsynchronously );

        private readonly Channel<(int Turn, TimeSpan Delay)> _published = Channel.CreateUnbounded<(int Turn, TimeSpan Delay)>( );

        private int _asked;

        private int _subscribed;

        internal IEnumerable<string> Paths( )
        {
            Volatile.Write( ref _subscribed, Volatile.Read( ref _asked ) );

            return [target];
        }

        internal async Task PublishAsync( WatchHealth health, CancellationToken stop )
        {
            var watcher = await _watcher.Task.WaitAsync( stop );
            var delay = ( TimeSpan ) RetryDelay.Invoke( watcher, null )!;

            _published.Writer.TryWrite( (Volatile.Read( ref _subscribed ), delay) );
        }

        internal void Watch( SettingsFileWatcher watcher ) => _watcher.SetResult( watcher );

        /// <summary>Marks the chain as changed, as a rename or a removal in it does.</summary>
        internal void ChangeStructure( ) => Lost.SetValue( _watcher.Task.Result, 1 );

        internal async Task<TimeSpan> NextAsync( )
        {
            var turn = Interlocked.Increment( ref _asked );
            var watcher = await _watcher.Task;
            watcher.Wake( );

            using var deadline = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
            deadline.CancelAfter( TimeSpan.FromSeconds( 10 ) );
            while ( true )
            {
                var published = await _published.Reader.ReadAsync( deadline.Token );
                if ( published.Turn >= turn )
                {
                    return published.Delay;
                }
            }
        }
    }
}
