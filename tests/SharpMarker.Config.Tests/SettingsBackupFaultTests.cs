using SharpMarker.Config.Storage;

namespace SharpMarker.Config.Tests;

public sealed class SettingsBackupFaultTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sm-settings-backup-fault-" ).FullName;

    [Fact]
    public void AFailedWriteBeforeItsCallbackIsNotRetriedAsANameCollision( )
    {
        var paths = Seed( );
        var attempts = 0;
        var files = FileOperations.Durable with
        {
            WriteNewFile = ( path, _ ) =>
            {
                attempts++;
                if ( attempts > 1 )
                {
                    throw new InvalidOperationException( "A write failure must not retry indefinitely." );
                }

                File.WriteAllText( path, "partial" );

                throw new IOException( "No space" );
            }
        };

        var store = new ConfigurationStore( paths, files: files );
        var loaded = store.Load( );
        var result = store.Save( Changed( loaded.Config ) );
        Assert.Equal( SettingsError.Io, result.Error );
        Assert.Equal( 1, attempts );
        Assert.Equal( Original, File.ReadAllText( paths.Config ) );
    }

    [Fact]
    public void ARealCreateNewCollisionRetriesWithoutReplacingTheClaimedFile( )
    {
        var paths = Seed( );
        var durable = FileOperations.Durable;
        string? claimed = null;
        var files = durable with
        {
            WriteNewFile = ( path, write ) =>
            {
                if ( claimed is null )
                {
                    claimed = path;
                    File.WriteAllText( path, "claimed" );
                }

                durable.WriteNewFile( path, write );
            }
        };

        var store = new ConfigurationStore( paths, files: files );
        var loaded = store.Load( );
        Assert.True( store.Save( Changed( loaded.Config ) ).Success );
        Assert.NotNull( claimed );
        Assert.Equal( "claimed", File.ReadAllText( claimed ) );
        Assert.Contains( Directory.GetFiles( _root, "config.json.*.bak" ), path => File.ReadAllText( path ) == Original );
    }

    private AppPaths Seed( )
    {
        var paths = AppPaths.ForProfile( _root );
        File.WriteAllText( paths.Config, Original );

        return paths;
    }

    private static AppConfig Changed( AppConfig config ) => config with { Toolbar = config.Toolbar with { RememberState = false } };

    public void Dispose( ) => Directory.Delete( _root, recursive: true );

    private const string Original = "{\"toolbar\":{\"rememberState\":true}}";
}
