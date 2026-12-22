using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Styles;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

public sealed class StyleLibraryWatcherTests : IDisposable
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds( 20 );

    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "sm-style-watcher-" );

    private string Path => System.IO.Path.Combine( _root.FullName, "styles.json" );

    public void Dispose( ) => _root.Delete( true );

    [Fact]
    public async Task AnExternalWritePublishesTheLoadedLibraryOnce( )
    {
        var store = new StyleLibraryStore( Path );
        Assert.True( store.Save( StyleLibrary.BuiltIns ).Success );
        var known = store.Load( ).Version;
        var seen = new System.Collections.Concurrent.BlockingCollection<SettingsReadResult<StyleLibrary>>( );
        var started = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        await using var watcher = new StyleLibraryWatcher( Path, LoadAndTell, seen.Add, known );

        // A first read during the save can find the old file with a new change time, which counts as a change of its own.
        await started.Task.WaitAsync( Patience, TestContext.Current.CancellationToken );
        Assert.True( new StyleLibraryStore( Path ).Save( Edited( ) ).Success );

        Assert.True( seen.TryTake( out var read, Patience ) );
        Assert.Null( read.Error );
        Assert.Contains( "Deck", read.Value!.Palettes.Select( palette => palette.Name ) );
        Assert.NotEqual( known, read.Version );
        await Task.Delay( 300, TestContext.Current.CancellationToken );
        Assert.Empty( seen );

        SettingsReadResult<StyleLibrary> LoadAndTell( )
        {
            var loaded = store.Load( );
            started.TrySetResult( );

            return loaded;
        }
    }

    [Fact]
    public async Task AnInvalidFileIsPublishedAsAnError( )
    {
        var store = new StyleLibraryStore( Path );
        Assert.True( store.Save( StyleLibrary.BuiltIns ).Success );
        var seen = new System.Collections.Concurrent.BlockingCollection<SettingsReadResult<StyleLibrary>>( );
        await using var watcher = new StyleLibraryWatcher( Path, store.Load, seen.Add, store.Load( ).Version );

        await File.WriteAllTextAsync( Path, "{ not json", TestContext.Current.CancellationToken );

        Assert.True( seen.TryTake( out var read, Patience ) );
        Assert.Equal( SettingsError.InvalidJson, read.Error );
    }

    [Fact]
    public async Task ADisposedWatcherPublishesNothingMore( )
    {
        var store = new StyleLibraryStore( Path );
        Assert.True( store.Save( StyleLibrary.BuiltIns ).Success );
        var seen = new System.Collections.Concurrent.BlockingCollection<SettingsReadResult<StyleLibrary>>( );
        var watcher = new StyleLibraryWatcher( Path, store.Load, seen.Add, store.Load( ).Version );
        await watcher.DisposeAsync( );
        await watcher.DisposeAsync( );

        await File.WriteAllTextAsync( Path, "{ not json", TestContext.Current.CancellationToken );
        Thread.Sleep( 300 );

        Assert.Empty( seen );
    }

    /// <summary>
    /// The folder holding styles.json is moved aside and a new one takes its place, as a restored backup or a synchronised profile does.
    /// The watch covers the folders above the file as the configuration watch does, so it follows the new folder rather than the old one.
    /// </summary>
    [Fact]
    public async Task AReplacedFolderIsFollowed( )
    {
        var folder = Directory.CreateDirectory( System.IO.Path.Combine( _root.FullName, "profile" ) );
        var path = System.IO.Path.Combine( folder.FullName, "styles.json" );
        var store = new StyleLibraryStore( path );
        Assert.True( store.Save( StyleLibrary.BuiltIns ).Success );
        var seen = new System.Collections.Concurrent.BlockingCollection<SettingsReadResult<StyleLibrary>>( );
        await using var watcher = new StyleLibraryWatcher( path, store.Load, seen.Add, store.Load( ).Version );

        Directory.Move( folder.FullName, System.IO.Path.Combine( _root.FullName, "aside" ) );
        Assert.True( seen.TryTake( out _, Patience ) );
        Directory.CreateDirectory( folder.FullName );
        Assert.True( new StyleLibraryStore( path ).Save( Edited( ) ).Success );

        Assert.True( seen.TryTake( out var read, Patience ) );
        Assert.Contains( "Deck", read.Value!.Palettes.Select( palette => palette.Name ) );
    }

    /// <summary>
    /// A first start has no profile folder yet. The folders above it are watched, so creating it is seen at once; the watch of the file's
    /// folder alone retried every two seconds. The clock moves by the settling delay alone, so no retry can be what publishes the library.
    /// </summary>
    [Fact]
    public async Task AProfileFolderCreatedLaterIsWatchedAtOnce( )
    {
        var folder = System.IO.Path.Combine( _root.FullName, "profile" );
        var path = System.IO.Path.Combine( folder, "styles.json" );
        var store = new StyleLibraryStore( path );
        var clock = ManualTimeProvider.Still( );
        var settle = TimeSpan.FromMilliseconds( 150 );
        var seen = new System.Collections.Concurrent.BlockingCollection<SettingsReadResult<StyleLibrary>>( );
        using var firstRead = new ManualResetEventSlim( );

        SettingsReadResult<StyleLibrary> Load( )
        {
            var read = store.Load( );
            firstRead.Set( );

            return read;
        }

        await using var watcher = new StyleLibraryWatcher( path, Load, seen.Add, store.Load( ).Version, clock );
        Assert.True( firstRead.Wait( Patience, TestContext.Current.CancellationToken ) );

        Directory.CreateDirectory( folder );
        Assert.True( new StyleLibraryStore( path ).Save( Edited( ) ).Success );
        Assert.True( SpinWait.SpinUntil( ( ) => clock.ArmedTimers( ).Contains( settle ), Patience ) );
        clock.Advance( settle );

        Assert.True( seen.TryTake( out var read, Patience ) );
        Assert.Contains( "Deck", read.Value!.Palettes.Select( palette => palette.Name ) );
    }

    /// <summary>The settling delay runs on the injected clock, so tests can drive it; it once used a real-time delay that no clock reached.</summary>
    [Fact]
    public async Task TheSettlingDelayRunsOnTheGivenClock( )
    {
        var store = new StyleLibraryStore( Path );
        Assert.True( store.Save( StyleLibrary.BuiltIns ).Success );
        var time = new ManualTimeProvider( systemTime: new( ) );
        var seen = new System.Collections.Concurrent.BlockingCollection<SettingsReadResult<StyleLibrary>>( );
        using var firstRead = new ManualResetEventSlim( );

        SettingsReadResult<StyleLibrary> Load( )
        {
            var read = store.Load( );
            firstRead.Set( );

            return read;
        }

        await using var watcher = new StyleLibraryWatcher( Path, Load, seen.Add, store.Load( ).Version, time );

        // The watcher reads the file once when it starts. The edit waits for that read, so only a settled change can deliver it.
        Assert.True( firstRead.Wait( Patience, TestContext.Current.CancellationToken ) );
        Assert.True( new StyleLibraryStore( Path ).Save( Edited( ) ).Success );

        Assert.True( seen.TryTake( out _, Patience ) );
        Assert.True( time.Timers > 0 );
    }

    private static StyleLibrary Edited( ) => StyleLibrary.BuiltIns with
    {
        Palettes = StyleLibrary.BuiltIns.Palettes.Add( new ColorPalette( "Deck", [new Rgba( 1, 2, 3 )] ) )
    };
}
