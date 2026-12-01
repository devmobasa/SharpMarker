using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

/// <summary>A directory that leaves the watched chain, as a link's old target does, drops what the watch knew about its health.</summary>
[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
[Trait( "Category", "Linux" )]
public sealed class WatchedChainTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sm-watched-chain-" ).FullName;

    private AppPaths Paths => new( Path.Combine( _root, "state" ), Path.Combine( _root, "config" ), _root, Path.Combine( _root, "data" ) );

    public void Dispose( ) => Directory.Delete( _root, recursive: true );

    /// <summary>
    /// The configuration links into a folder that cannot be listed, so its watch fails and is reported. The link then points elsewhere and
    /// back again. The folder left the chain in between, so failing again is a new failure and is reported again. Its retry and report
    /// were once kept forever, and the second failure went unreported.
    /// </summary>
    [Fact]
    public async Task AFolderThatLeavesTheChainAndFailsAgainIsReportedAgain( )
    {
        var unlistable = Folder( "unlistable", 30 );
        var other = Folder( "other", 40 );
        var link = Path.Combine( _root, "linked" );
        Directory.CreateSymbolicLink( link, unlistable );
        File.SetUnixFileMode( unlistable, UnixFileMode.UserExecute | UnixFileMode.UserWrite );
        try
        {
            await using var watcher = new ConfigurationWatcher( new ConfigurationStore( Paths, Path.Combine( link, "config.json" ) ) );
            Assert.Contains( (await NextAsync( watcher, 30 )).Issues, issue => IsWatchFailure( issue, unlistable ) );

            Retarget( link, other );
            Assert.DoesNotContain( (await NextAsync( watcher, 40 )).Issues, issue => IsWatchFailure( issue, unlistable ) );

            Retarget( link, unlistable );
            Assert.Contains( (await NextAsync( watcher, 30 )).Issues, issue => IsWatchFailure( issue, unlistable ) );
        }
        finally
        {
            File.SetUnixFileMode( unlistable, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
        }
    }

    private static bool IsWatchFailure( ConfigIssue issue, string directory ) =>
        issue is { Key: "watcher", Error: SettingsError.Io } && issue.Path == directory;

    /// <summary>The next reload that reads the given font size.</summary>
    private static async Task<ConfigLoadResult> NextAsync( ConfigurationWatcher watcher, float fontSize )
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        deadline.CancelAfter( TimeSpan.FromSeconds( 10 ) );
        while ( true )
        {
            var reload = await watcher.Reloads.ReadAsync( deadline.Token );
            if ( reload.Config.Drawing.FontSize == fontSize )
            {
                return reload;
            }
        }
    }

    private string Folder( string name, int fontSize )
    {
        var folder = Directory.CreateDirectory( Path.Combine( _root, name ) ).FullName;
        File.WriteAllText( Path.Combine( folder, "config.json" ), "{\"drawing\":{\"fontSize\":" + fontSize + "}}" );

        return folder;
    }

    /// <summary>Retargets a directory link; the watcher also reconciles the missing path between its removal and recreation.</summary>
    private void Retarget( string link, string target )
    {
        Directory.Delete( link );
        Directory.CreateSymbolicLink( link, target );
    }
}
