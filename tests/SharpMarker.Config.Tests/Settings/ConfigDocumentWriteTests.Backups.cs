using System.Globalization;
using SharpMarker.Config.Storage;

namespace SharpMarker.Config.Tests;

public sealed partial class ConfigDocumentWriteTests
{
    private string[] Backups( ) => Directory.GetFiles( Path.GetDirectoryName( Paths.Config )!, "config.json.*.bak" );

    [Theory]
    [InlineData( "{ broken /* preserve this */" )]
    [InlineData( "" )]
    [InlineData( "[1,2,3]" )]
    public void RepairPublishesAFullDocumentAfterBackingUpTheExactOldBytes( string original )
    {
        var store = Authored( original );
        var loaded = store.Load( );
        var saved = new AppConfig { Drawing = new( ) { FontSize = 32 } };
        Assert.True( store.Save( saved, loaded.Version ).Success );
        Assert.Equal( ConfigurationStore.Format( saved ), File.ReadAllText( Paths.Config ) );
        Assert.Equal( original, File.ReadAllText( Assert.Single( Backups( ) ) ) );
        Assert.Equal( 32, store.Load( ).Config.Drawing.FontSize );
    }

    [Theory]
    [InlineData( UnixFileMode.UserRead | UnixFileMode.UserWrite )]
    [InlineData( UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead )]
    [Trait( "Category", "Unix" )]
    public void BackupCopiesPermissionsAndFlushesBeforePublishing( UnixFileMode mode )
    {
        const string original = "{\"drawing\":{\"fontSize\":20}}";
        var events = new List<string>( );
        var durable = FileOperations.Durable;
        var files = durable with
        {
            WriteNewFile = ( path, write ) =>
            {
                if ( path.EndsWith( ".bak", StringComparison.Ordinal ) )
                {
                    events.Add( "backup" );
                }
                else
                {
                    Assert.Equal( ["backup", "flush"], events );
                    Assert.Equal( original, File.ReadAllText( Assert.Single( Backups( ) ) ) );
                    Assert.Equal( original, File.ReadAllText( Paths.Config ) );
                    events.Add( "publish" );
                }

                durable.WriteNewFile( path, write );
            },
            FlushDirectory = path =>
            {
                durable.FlushDirectory( path );
                events.Add( "flush" );
            }
        };
        var store = Authored( original, files );
        File.SetUnixFileMode( Paths.Config, mode );
        var loaded = store.Load( );
        var saved = loaded.Config with { Drawing = loaded.Config.Drawing with { FontSize = 32 } };
        Assert.True( store.Save( saved, loaded.Version ).Success );
        var backup = Assert.Single( Backups( ) );
        Assert.Equal( mode, File.GetUnixFileMode( backup ) );
        Assert.Equal( mode, File.GetUnixFileMode( Paths.Config ) );
        var stamp = Path.GetFileName( backup )["config.json.".Length..^".bak".Length];
        Assert.True( DateTime.TryParseExact( stamp, "yyyyMMdd_HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out _ ) );
        Assert.Equal( ["backup", "flush", "publish", "flush"], events );
    }

    [Theory]
    [InlineData( 6 )]
    [InlineData( 12 )]
    public void ChangingSavesKeepTheNewestFiveEvenWhenPrunedNamesAreReused( int count )
    {
        var store = Authored( "{\"drawing\":{\"fontSize\":20}}" );
        var directory = Path.GetDirectoryName( Paths.Config )!;
        var unrelated = new[]
        {
            "unrelated.bak", "config.json.notes.bak", "config.json.20261029_000000-0.bak",
            "config.json.20261029_000000-01.bak", "config.json.20269999_000000.bak", "config.json.20261029_000000-1.extra.bak"
        };
        foreach ( var name in unrelated )
        {
            File.WriteAllText( Path.Combine( directory, name ), "keep" );
        }

        var history = new List<string>( );
        for ( var size = 21; size < 21 + count; size++ )
        {
            history.Add( File.ReadAllText( Paths.Config ) );
            var loaded = store.Load( );
            var saved = loaded.Config with { Drawing = loaded.Config.Drawing with { FontSize = size } };
            Assert.True( store.Save( saved, loaded.Version ).Success );
        }

        var backups = Backups( ).Where( path => !unrelated.Contains( Path.GetFileName( path ), StringComparer.Ordinal ) ).ToArray( );
        Assert.Equal( 5, backups.Length );
        Assert.Equal( history.TakeLast( 5 ).Order( StringComparer.Ordinal ), backups.Select( File.ReadAllText ).Order( StringComparer.Ordinal ) );
        foreach ( var name in unrelated )
        {
            Assert.Equal( "keep", File.ReadAllText( Path.Combine( directory, name ) ) );
        }
    }

    [Fact]
    public void AClaimedTimestampNameGetsAnExclusiveNumericSuffix( )
    {
        string? claim = null;
        var durable = FileOperations.Durable;
        var files = durable with
        {
            WriteNewFile = ( path, write ) =>
            {
                if ( claim is null && path.EndsWith( ".bak", StringComparison.Ordinal ) )
                {
                    claim = path;
                    File.WriteAllText( claim, "claimed" );
                }

                durable.WriteNewFile( path, write );
            }
        };

        var store = Authored( "{\"drawing\":{\"fontSize\":20}}", files );
        var loaded = store.Load( );
        var saved = loaded.Config with { Drawing = loaded.Config.Drawing with { FontSize = 32 } };
        Assert.True( store.Save( saved, loaded.Version ).Success );
        Assert.NotNull( claim );
        Assert.Equal( 2, Backups( ).Length );
        var backup = Assert.Single( Backups( ), path => File.ReadAllText( path ) != "claimed" );
        Assert.EndsWith( "-1.bak", backup );
        Assert.Equal( claim[..^4] + "-1.bak", backup );
        Assert.Equal( "{\"drawing\":{\"fontSize\":20}}"u8.ToArray( ), File.ReadAllBytes( backup ) );
        Assert.Equal( "claimed", File.ReadAllText( claim ) );
    }

    [Fact]
    public void SymlinkedConfigurationIsRefusedWithoutBackupsOrTargetWrites( )
    {
        const string original = "{ /* linked */ \"drawing\":{\"fontSize\":20}}";
        var targetDirectory = Directory.CreateDirectory( Path.Combine( _root, "target" ) ).FullName;
        var linkDirectory = Directory.CreateDirectory( Path.Combine( _root, "links" ) ).FullName;
        var target = Path.Combine( targetDirectory, "actual.json" );
        var link = Path.Combine( linkDirectory, "chosen.json" );
        File.WriteAllText( target, original );
        File.CreateSymbolicLink( link, target );
        var store = new ConfigurationStore( Paths, link );
        var loaded = store.Load( );
        var saved = loaded.Config with { Drawing = loaded.Config.Drawing with { FontSize = 32 } };
        Assert.True( loaded.HasFileError );
        Assert.False( store.Save( saved, loaded.Version ).Success );
        Assert.Equal( original, File.ReadAllText( target ) );
        Assert.Empty( Directory.GetFiles( linkDirectory, "chosen.json.*.bak" ) );
        Assert.Empty( Directory.GetFiles( targetDirectory, "*.bak" ) );
        Assert.Equal( target, new FileInfo( link ).LinkTarget );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public void ReadOnlyBackupDirectoryRefusesSaveWithoutChangingTheConfig( )
    {
        Assert.SkipWhen( LinuxFileStatus.OfLink( _root )?.UserId == 0, "Root bypasses directory write permissions." );
        const string original = "{\"drawing\":{\"fontSize\":20}}";
        var target = Path.Combine( _root, "target.json" );
        var directory = Directory.CreateDirectory( Path.Combine( _root, "readonly" ) ).FullName;
        var link = Path.Combine( directory, "config.json" );
        File.WriteAllText( target, original );
        File.CreateSymbolicLink( link, target );
        var store = new ConfigurationStore( Paths, link );
        var loaded = store.Load( );
        File.SetUnixFileMode( directory, UnixFileMode.UserRead | UnixFileMode.UserExecute );
        try
        {
            var saved = loaded.Config with { Drawing = loaded.Config.Drawing with { FontSize = 32 } };
            Assert.Equal( SettingsError.Io, store.Save( saved, loaded.Version ).Error );
            Assert.Equal( original, File.ReadAllText( target ) );
            Assert.Empty( Directory.GetFiles( directory, "*.bak" ) );
        }
        finally
        {
            File.SetUnixFileMode( directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
        }
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AFailedBackupWriteOrFlushNeverPublishesAndRemovesAnIncompleteCopy( bool flushFailure )
    {
        const string original = "{\"drawing\":{\"fontSize\":20}}";
        var durable = FileOperations.Durable;
        var files = durable with
        {
            WriteNewFile = ( path, write ) => durable.WriteNewFile( path, stream =>
            {
                write( stream );
                if ( !flushFailure )
                {
                    throw new IOException( "Backup write failed." );
                }
            } ),
            FlushDirectory = _ => throw new IOException( "Backup flush failed." )
        };
        var store = Authored( original, files );
        var loaded = store.Load( );
        var saved = loaded.Config with { Drawing = loaded.Config.Drawing with { FontSize = 32 } };
        Assert.Equal( SettingsError.Io, store.Save( saved, loaded.Version ).Error );
        Assert.Equal( original, File.ReadAllText( Paths.Config ) );
        Assert.Empty( Backups( ) );
    }
}
