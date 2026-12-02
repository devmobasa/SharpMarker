using SharpMarker.Config;
using SharpMarker.Config.Storage;

namespace SharpMarker.Config.Tests;

public sealed class WriterRegressionTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sm-writer-" ).FullName;

    private AppPaths Paths => new( _root + "/s", _root + "/c", _root, _root + "/d" );

    [Fact]
    public void LoadedVersionRefusesExternalEditAndChangedIdentityEvenWithSameBytes( )
    {
        var store = new ConfigurationStore( Paths );
        Assert.True( store.Save( new AppConfig( ) )
            .Success );

        var snapshot = store.Load( );
        File.WriteAllText( Paths.Config, "{\"drawing\":{\"fontSize\":41}}" );
        var external = File.ReadAllBytes( Paths.Config );
        Assert.Equal( SettingsError.Conflict, store.SaveSnapshot( snapshot with
        {
            Config = snapshot.Config with { Drawing = snapshot.Config.Drawing with { FontSize = 32 } }
        } )
            .Error );

        Assert.Equal( external, File.ReadAllBytes( Paths.Config ) );
        snapshot = store.Load( );
        var temporary = Paths.Config + ".other";
        File.WriteAllBytes( temporary, external );
        File.Move( temporary, Paths.Config, true );
        Assert.Equal( SettingsError.Conflict, store.SaveSnapshot( snapshot )
            .Error );

        Assert.Equal( external, File.ReadAllBytes( Paths.Config ) );
        Assert.True( store.SaveSnapshot( store.Load( ) )
            .Success );
    }

    [Fact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task ConcurrentAuthoredSavesQueueUntilEarlierPublicationFinishes( )
    {
        using var entered = new ManualResetEventSlim( );
        using var release = new ManualResetEventSlim( );
        var writes = 0;
        var durable = FileOperations.Durable;
        var files = durable with
        {
            WriteNewFile = ( path, write ) =>
            {
                if ( Interlocked.Increment( ref writes ) == 1 )
                {
                    entered.Set( );
                    Assert.True( release.Wait( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken ) );
                }

                durable.WriteNewFile( path, write );
            }
        };

        var store = new ConfigurationStore( Paths, files: files );
        var waiting = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        store.WriterWaiting = ( ) => waiting.TrySetResult( );
        var first = Task.Run( ( ) => store.Save( new AppConfig { Drawing = new( ) { FontSize = 30 } } ), TestContext.Current.CancellationToken );
        Assert.True( entered.Wait( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken ) );
        var second = Task.Run( ( ) => store.Save( new AppConfig { Drawing = new( ) { FontSize = 40 } } ), TestContext.Current.CancellationToken );
        try
        {
            await waiting.Task.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );
            Assert.False( second.IsCompleted );
        }
        finally
        {
            release.Set( );
        }

        Assert.True( (await first).Success );
        Assert.True( (await second).Success );
        Assert.Equal( 40, store.Load( )
            .Config.Drawing.FontSize );
    }

    /// <summary>
    /// A save of an existing file reads it three times under the lock: once for the admission, the version and the edit's input, and again
    /// before the backup and before publication. It no longer reads the file back after publishing it.
    /// </summary>
    [Fact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public void ASaveReadsTheFileOnceToAdmitItAndOnlyRechecksItBeforeReplacingIt( )
    {
        var reads = 0;
        var files = FileOperations.Durable with
        {
            ReadRegular = ( path, limit ) =>
            {
                reads += path == Paths.Config ? 1 : 0;

                return NativeFiles.ReadRegular( path, limit );
            }
        };

        var store = new ConfigurationStore( Paths, files: files );
        Assert.True( store.Save( new AppConfig( ) ).Success );
        store.Load( );
        reads = 0;

        Assert.True( store.Save( new AppConfig { Drawing = new( ) { FontSize = 30 } } ).Success );

        Assert.Equal( 3, reads );
        Assert.Equal( 30, store.Load( ).Config.Drawing.FontSize );
    }

    public void Dispose( ) => Directory.Delete( _root, true );
}
