using SharpMarker.Config;
using SharpMarker.Config.Storage;

namespace SharpMarker.Config.Tests;

public sealed class PreferencesAndReloadTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sharp-next-preferences-" ).FullName;

    private AppPaths Paths => new( Path.Combine( _root, "state" ), Path.Combine( _root, "config" ), _root, Path.Combine( _root, "data" ) );

    [Fact]
    public void StepSwitchesRestoreFromTheToolbarSnapshotAndResetWhenTheirAuthoredSeedChanges( )
    {
        var authored = new ToolbarConfig( );
        var store = new UiPreferencesStore( Paths, authored );
        Assert.True( store.Save( authored with { StepSection = true, StepDelay = true } ).Success );

        var restarted = new UiPreferencesStore( Paths, authored ).Load( );
        Assert.True( restarted.Restored );
        Assert.True( restarted.Toolbar.StepSection );
        Assert.True( restarted.Toolbar.StepDelay );

        var changed = store.Reconfigure( new( ) { Toolbar = authored with { StepSection = true } } );
        Assert.False( changed.Restored );
        Assert.True( changed.Toolbar.StepSection );
        Assert.False( changed.Toolbar.StepDelay );
    }

    [Fact]
    public void UiPreferencesAreSeparateInvalidateOnAuthoredChangesAndAreDeletedWhenDisabled( )
    {
        var config = new ConfigurationStore( Paths );
        Assert.True( config.Save( new( ) )
            .Success );

        var configBytes = File.ReadAllBytes( config.WritePath );
        var authored = new ToolbarConfig( );
        var preferences = new UiPreferencesStore( Paths, authored );
        Assert.True( preferences.Save( authored with { PositionX = 0.75f, Layout = ToolbarLayout.Advanced } )
            .Success );

        var restored = preferences.Load( );
        Assert.True( restored.Restored );
        Assert.Equal( 0.75f, restored.Toolbar.PositionX );
        Assert.Equal( ToolbarLayout.Advanced, restored.Toolbar.Layout );
        Assert.Equal( configBytes, File.ReadAllBytes( config.WritePath ) );

        var changed = new UiPreferencesStore( Paths, authored with { UseIcons = false } ).Load( );
        Assert.False( changed.Restored );
        Assert.False( changed.Toolbar.UseIcons );
        Assert.Equal( 0.5f, changed.Toolbar.PositionX );

        var disabled = new UiPreferencesStore( Paths, authored with { RememberState = false } );
        Assert.False( disabled.Load( )
            .Restored );

        Assert.False( File.Exists( Paths.Ui ) );
        Assert.True( disabled.Save( authored )
            .Success );

        Assert.False( File.Exists( Paths.Ui ) );
    }

    [Fact]
    public void FutureSettingsAndSpecialTargetsAreNotOverwrittenAndUiFaultRetainsPriorState( )
    {
        var config = new ConfigurationStore( Paths );
        Directory.CreateDirectory( Path.GetDirectoryName( config.WritePath )! );
        File.WriteAllText( config.WritePath, "{\"schemaVersion\":999}" );
        var original = File.ReadAllBytes( config.WritePath );
        Assert.Equal( SettingsError.UnsupportedSchema, config.Save( new( ) )
            .Error );

        Assert.Equal( original, File.ReadAllBytes( config.WritePath ) );

        var target = Path.Combine( _root, "directory" );
        Directory.CreateDirectory( target );
        Assert.Equal( SettingsError.Io, new ConfigurationStore( Paths, target ).Save( new( ) )
            .Error );

        var link = Path.Combine( _root, "link.json" );
        File.CreateSymbolicLink( link, config.WritePath );
        Assert.Equal( SettingsError.SymbolicLink, new ConfigurationStore( Paths, link ).Save( new( ) )
            .Error );

        Assert.Equal( original, File.ReadAllBytes( config.WritePath ) );

        var preferences = new UiPreferencesStore( Paths, new( ) );
        Assert.True( preferences.Save( new( ) { PositionX = 0.75f } )
            .Success );

        var previous = File.ReadAllBytes( Paths.Ui );
        var files = FileOperations.Durable with { Move = ( _, _, _ ) => throw new IOException( "Interrupted" ) };
        Assert.Equal( SettingsError.Io, new UiPreferencesStore( Paths, new( ), files ).Save( new( ) )
            .Error );

        Assert.Equal( previous, File.ReadAllBytes( Paths.Ui ) );
    }

    [Fact]
    public async Task RealWatcherReloadsAtomicCreationReplacementAndDeletionAndStopsBeforeDisposalReturns( )
    {
        var custom = Path.Combine( _root, "new-parent", "custom.json" );
        var store = new ConfigurationStore( Paths, custom );
        Assert.True( new ConfigurationStore( Paths ).Save( new( ) { Drawing = new( ) { FontSize = 26 } } )
            .Success );

        await using var watcher = new ConfigurationWatcher( store );

        Assert.True( store.Save( new( ) { Drawing = new( ) { FontSize = 24 } } )
            .Success );

        await WaitForSize( watcher, 24 );
        Assert.True( store.Save( new( ) { Drawing = new( ) { FontSize = 32 } } )
            .Success );

        await WaitForSize( watcher, 32 );
        File.Delete( custom );
        var deleted = await WaitForSize( watcher, 26 );
        Assert.Equal( Paths.Config, deleted.ReadPath );
        await watcher.DisposeAsync( );
        store.Load( );
        Assert.True( store.Save( new( ) )
            .Success );

        while ( watcher.Reloads.TryRead( out _ ) )
        {
        }

        Assert.True( watcher.Reloads.Completion.IsCompleted );
    }

    private static async Task<ConfigLoadResult> WaitForSize( ConfigurationWatcher watcher, float size )
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        deadline.CancelAfter( TimeSpan.FromSeconds( 5 ) );
        while ( true )
        {
            var result = await watcher.Reloads.ReadAsync( deadline.Token );
            if ( result.Config.Drawing.FontSize == size )
            {
                return result;
            }
        }
    }

    [Fact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public void PathsExpandHomeAndEnvironmentWithoutCreatingCaptureDirectoriesOnConfigRead( )
    {
        var path = ConfigPaths.Expand( " ~/Pictures ", "/home/example" );
        Assert.Equal( "/home/example/Pictures", path );
        Assert.Equal( _root, ConfigPaths.Expand( _root ) );
        Assert.Equal( Environment.GetEnvironmentVariable( "HOME" ), ConfigPaths.Expand( "%HOME%" ) );
        Assert.False( Directory.Exists( Path.Combine( _root, "captures" ) ) );
        var config = new ConfigurationStore( Paths );
        Assert.True( config.Save( new( ) { Capture = new( ) { ScreenshotDirectory = Path.Combine( _root, "captures" ) } } )
            .Success );

        Assert.Equal( Path.Combine( _root, "captures" ), config.Load( )
            .Config.Capture.ScreenshotDirectory );

        Assert.False( Directory.Exists( Path.Combine( _root, "captures" ) ) );
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
