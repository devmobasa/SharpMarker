using System.Diagnostics;
using System.Reflection;
using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Config.Tests;

[Trait( "Category", "WindowsKnownFailure" )]
public sealed class LateWatcherErrorTests
{
    [Fact]
    [Trait( "Category", "MacKnownFailure" )]
    public async Task RepeatedLateErrorsReportOnceUntilASubscriptionRemainsQuiet( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-late-watch-" ).FullName;

        try
        {
            var paths = new AppPaths( Path.Combine( root, "state" ), Path.Combine( root, "config" ), root, Path.Combine( root, "data" ) );
            var store = new ConfigurationStore( paths );
            Assert.True( store.Save( new( ) )
                .Success );

            var clock = new ManualTimeProvider( systemTime: new( Speed: 10 ) );
            await using var watcher = new ConfigurationWatcher( store, clock );
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var files = ( SettingsFileWatcher ) typeof( ConfigurationWatcher ).GetField( "_files", flags )!.GetValue( watcher )!;

            var raise = typeof( FileSystemWatcher ).GetMethod( "OnError", BindingFlags.Instance | BindingFlags.NonPublic )!;
            var failed = new HashSet<FileSystemWatcher>( );
            var count = 0;
            var inject = 1;

            // Constructor subscriptions are stable before the first injected failure.
            var initial = files.WatcherOf( root )!;
            failed.Add( initial );
            count++;
            clock.OnStamp = ( ) =>
            {
                // GetTimestamp is called by the watcher worker at retry/settling boundaries.
                // The worker alone reads its subscriptions; the test reads only atomic counters.
                if ( Volatile.Read( ref inject ) != 0 && files.WatcherOf( root ) is { } current && failed.Add( current ) )
                {
                    Interlocked.Increment( ref count );
                    raise.Invoke( current, [new ErrorEventArgs( new InternalBufferOverflowException( "late native error" ) )] );
                }
            };

            raise.Invoke( initial, [new ErrorEventArgs( new InternalBufferOverflowException( "initial native error" ) )] );
            var failures = 0;
            var recoveries = 0;
            var elapsed = Stopwatch.StartNew( );
            while ( elapsed.Elapsed < TimeSpan.FromSeconds( 1.5 ) )
            {
                while ( watcher.Reloads.TryRead( out var result ) )
                {
                    if ( result.Issues.Any( issue => issue.Key == "watcher" ) )
                    {
                        failures++;
                    }
                    else
                    {
                        recoveries++;
                    }
                }

                await Task.Delay( 10, TestContext.Current.CancellationToken );
            }

            Volatile.Write( ref inject, 0 );
            Assert.True( Volatile.Read( ref count ) >= 2, "The error must reach a replacement subscription too." );
            Assert.Equal( 1, failures );
            Assert.Equal( 0, recoveries );
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
            deadline.CancelAfter( TimeSpan.FromSeconds( 8 ) );
            var recovered = await watcher.Reloads.ReadAsync( deadline.Token );
            Assert.DoesNotContain( recovered.Issues, issue => issue.Key == "watcher" );
        }
        finally
        {
            Directory.Delete( root, recursive: true );
        }
    }
}
