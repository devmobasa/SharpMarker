using System.Diagnostics;
using System.Globalization;
using System.Text;
using SharpMarker.Config.Storage;

namespace SharpMarker.Config.Tests;

public sealed partial class ConfigDocumentWriteTests
{
    [Fact]
    [Trait( "Category", "Unix" )]
    public void BackupPermissionsStayOnTheOpenedFileAfterAPathSwap( )
    {
        const string original = "{\"drawing\":{\"fontSize\":20}}";
        const UnixFileMode configMode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead;
        const UnixFileMode sentinelMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        var sentinel = Path.Combine( _root, "sentinel" );
        var retained = Path.Combine( _root, "retained" );
        File.WriteAllText( sentinel, "keep" );
        File.SetUnixFileMode( sentinel, sentinelMode );
        var durable = FileOperations.Durable;
        var files = durable with
        {
            WriteNewFile = ( path, write ) => durable.WriteNewFile( path, stream =>
            {
                if ( path.EndsWith( ".bak", StringComparison.Ordinal ) )
                {
                    File.Move( path, retained );
                    File.CreateSymbolicLink( path, sentinel );
                }

                write( stream );
            } )
        };
        var store = Authored( original, files );
        File.SetUnixFileMode( Paths.Config, configMode );
        var loaded = store.Load( );
        var saved = loaded.Config with { Drawing = loaded.Config.Drawing with { FontSize = 32 } };
        var result = store.Save( saved, loaded.Version );
        Assert.Equal( sentinelMode, File.GetUnixFileMode( sentinel ) );
        Assert.Equal( "keep", File.ReadAllText( sentinel ) );
        Assert.True( result.Success );
        Assert.Equal( configMode, File.GetUnixFileMode( retained ) );
        Assert.Equal( original, File.ReadAllText( retained ) );
        Assert.Equal( 32, store.Load( ).Config.Drawing.FontSize );
    }

    [Fact]
    [Trait( "Category", "Unix" )]
    public void PublicationPermissionsNeverFollowAReplacedTemporaryPath( )
    {
        const UnixFileMode sentinelMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        var sentinel = Path.Combine( _root, "sentinel" );
        File.WriteAllText( sentinel, "keep" );
        File.SetUnixFileMode( sentinel, sentinelMode );
        var durable = FileOperations.Durable;
        var files = durable with
        {
            WriteNewFile = ( path, write ) =>
            {
                durable.WriteNewFile( path, write );
                if ( !path.EndsWith( ".bak", StringComparison.Ordinal ) )
                {
                    File.Delete( path );
                    File.CreateSymbolicLink( path, sentinel );
                }
            },
            Move = ( _, _, _ ) => throw new IOException( "Refuse publication after the staged swap." )
        };
        var store = Authored( "{\"drawing\":{\"fontSize\":20}}", files );
        File.SetUnixFileMode( Paths.Config, sentinelMode | UnixFileMode.GroupRead );
        var loaded = store.Load( );
        var saved = loaded.Config with { Drawing = loaded.Config.Drawing with { FontSize = 32 } };
        Assert.Equal( SettingsError.Io, store.Save( saved, loaded.Version ).Error );
        Assert.Equal( sentinelMode, File.GetUnixFileMode( sentinel ) );
        Assert.Equal( "keep", File.ReadAllText( sentinel ) );
        Assert.Equal( 20, store.Load( ).Config.Drawing.FontSize );
    }

    [Fact]
    public void PruningAReplacedEntryUnlinksOnlyTheBackupName( )
    {
        var sentinel = Path.Combine( _root, "sentinel" );
        File.WriteAllText( sentinel, "keep" );
        var swapped = false;
        var durable = FileOperations.Durable;
        var files = durable with
        {
            Delete = path =>
            {
                File.Delete( path );
                File.CreateSymbolicLink( path, sentinel );
                swapped = true;
                durable.Delete( path );
            }
        };
        var store = Authored( "{\"drawing\":{\"fontSize\":20}}", files );
        SeedOldBackups( );
        var loaded = store.Load( );
        var saved = loaded.Config with { Drawing = loaded.Config.Drawing with { FontSize = 32 } };
        Assert.True( store.Save( saved, loaded.Version ).Success );
        Assert.True( swapped );
        Assert.Equal( "keep", File.ReadAllText( sentinel ) );
        Assert.Equal( 5, Backups( ).Length );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    [Trait( "Category", "Performance" )]
    public void ManyUnknownRootKeysAndInvalidKnownValuesSaveWithinBudget( bool changeSetting )
    {
        const string invalid = "\"drawing\":{\"fontSize\":\"bad\",\"defaultThickness\":\"bad\"},\"session\":{\"save\":\"bad\"}";
        var text = new StringBuilder( "{" );
        for ( var index = 0; index < LocalNames.UnknownRootKeys; index++ )
        {
            text
                .Append( "\"k" )
                .Append( index.ToString( CultureInfo.InvariantCulture ) )
                .Append( "\":0/*x*/," );
        }

        text
            .Append( invalid )
            .Append( '}' );
        var original = text.ToString( );
        Assert.True( Encoding.UTF8.GetByteCount( original ) < StorageLimits.ConfigBytes );
        var store = Authored( original );
        var loaded = store.Load( );
        Assert.Equal( 3, loaded.Issues.Count( issue => issue.Error == SettingsError.InvalidValue ) );
        var saved = loaded.Config;
        if ( changeSetting )
        {
            saved = saved with { Drawing = saved.Drawing with { FontSize = 32 } };
        }

        var timer = Stopwatch.StartNew( );
        var result = store.Save( saved, loaded.Version );
        timer.Stop( );
        Assert.True( result.Success );
        var fontSize = changeSetting ? "32" : "20";
        var valid = "\"drawing\":{\"fontSize\":" + fontSize + ",\"defaultThickness\":6},\"session\":{\"save\":true}";
        var expected = original.Replace( invalid, valid, StringComparison.Ordinal );
        Assert.Equal( Encoding.UTF8.GetBytes( expected ), File.ReadAllBytes( Paths.Config ) );
        Assert.Equal( original, File.ReadAllText( Assert.Single( Backups( ) ) ) );
        Assert.True( timer.Elapsed < TimeSpan.FromSeconds( LocalNames.SaveBudgetSeconds ), $"Save took {timer.Elapsed}." );
    }
}

file static class LocalNames
{
    internal const int UnknownRootKeys = 40_000;

    internal const int SaveBudgetSeconds = 2;
}
