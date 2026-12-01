using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.TestSupport;

namespace SharpMarker.Config.Tests;

[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
public sealed class ConfigurationWatcherEventTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sm-config-recheck-" ).FullName;

    private AppPaths Paths => new( Path.Combine( _root, "state" ), Path.Combine( _root, "config" ), _root, Path.Combine( _root, "data" ) );

    [Fact]
    [Trait( "Category", "Unix" )]
    public async Task UnwatchableFolderReportsOnceAndUnchangedContentDoesNotReload( )
    {
        var folder = Directory.CreateDirectory( Path.Combine( _root, "unwatchable" ) ).FullName;

        var path = Path.Combine( folder, "config.json" );
        File.WriteAllText( path, "{\"drawing\":{\"fontSize\":30}}" );
        File.SetUnixFileMode( folder, UnixFileMode.UserExecute | UnixFileMode.UserWrite );
        try
        {
            await using var watcher = new ConfigurationWatcher( new ConfigurationStore( Paths, path ) );
            var seen = new List<ConfigLoadResult>( );
            using ( var idle = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken ) )
            {
                idle.CancelAfter( TimeSpan.FromMilliseconds( 3500 ) );
                try
                {
                    while ( true )
                    {
                        seen.Add( await watcher.Reloads.ReadAsync( idle.Token ) );
                    }
                }
                catch ( OperationCanceledException ) when ( idle.IsCancellationRequested )
                {
                }
            }

            Assert.InRange( seen.Count, 0, 1 );
            if ( seen.Count > 0 )
            {
                Assert.Contains( seen[0].Issues, issue => issue.Error == SettingsError.Io );
            }

            File.WriteAllText( path, "{\"drawing\":{\"fontSize\":31}}" );
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
            deadline.CancelAfter( TimeSpan.FromSeconds( 6 ) );
            Assert.Equal( 31, (await watcher.Reloads.ReadAsync( deadline.Token )).Config.Drawing.FontSize );
            await Task.Delay( 500, TestContext.Current.CancellationToken );
            Assert.False( watcher.Reloads.TryRead( out _ ) );
        }
        finally
        {
            File.SetUnixFileMode( folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
        }
    }

    [Fact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task HealthyWatcherIsEventDrivenWithoutAnyIdleTimer( )
    {
        var store = new ConfigurationStore( Paths );
        var initial = store.Save( new( ) );
        Assert.True( initial.Success, initial.Error.ToString( ) );
        var time = new ManualTimeProvider( systemTime: new( ) );
        await using var watcher = new ConfigurationWatcher( store, time );

        // A late event from the save above may start one 150 ms debounce under load; polling would keep creating timers.
        await Task.Delay( 1200, TestContext.Current.CancellationToken );
        var settled = time.Timers;
        await Task.Delay( 1200, TestContext.Current.CancellationToken );
        Assert.True( settled <= 1, $"{settled} timers were created before the watcher settled" );
        Assert.Equal( settled, time.Timers );
        Assert.False( watcher.Reloads.TryRead( out _ ) );
        Assert.True( store.SaveSnapshot( store.Load( ) with { Config = new( ) { Drawing = new( ) { FontSize = 31 } } } )
            .Success );

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        deadline.CancelAfter( TimeSpan.FromSeconds( 5 ) );
        Assert.Equal( 31, (await watcher.Reloads.ReadAsync( deadline.Token )).Config.Drawing.FontSize );
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
