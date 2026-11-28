using SharpMarker.Config.Storage;

namespace SharpMarker.Config.Tests;

/// <summary>An oversized settings file is refused with a typed error, never decoded, and left in place for recovery.</summary>
public sealed class SettingsSizeLimitTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sm-settings-limits-" ).FullName;

    private AppPaths Paths => new( Path.Combine( _root, "state" ), Path.Combine( _root, "config" ), _root, Path.Combine( _root, "data" ) );

    [Fact]
    public void AnOversizedConfigIsRefusedTypedAndKept( )
    {
        var paths = Paths;
        Sparse( paths.Config, StorageLimits.ConfigBytes + 1 );
        var store = new ConfigurationStore( paths );

        var before = GC.GetAllocatedBytesForCurrentThread( );
        var loaded = store.Load( );
        var allocated = GC.GetAllocatedBytesForCurrentThread( ) - before;

        Assert.Equal( new ConfigIssue( paths.Config, SettingsError.TooLarge ), Assert.Single( loaded.Issues ) );
        Assert.Null( loaded.ReadPath );
        Assert.InRange( allocated, 0, StorageLimits.ConfigBytes - 1 );
        Assert.Equal( SettingsError.TooLarge, store.SaveSnapshot( loaded )
            .Error );

        Assert.Equal( StorageLimits.ConfigBytes + 1, new FileInfo( paths.Config ).Length );
    }

    [Fact]
    public void AConfigAtItsLimitLoads( )
    {
        var paths = Paths;
        var store = new ConfigurationStore( paths );
        Assert.True( store.Save( new( ) )
            .Success );

        PadTo( paths.Config, StorageLimits.ConfigBytes );

        var loaded = new ConfigurationStore( paths ).Load( );

        Assert.Equal( paths.Config, loaded.ReadPath );
        Assert.Empty( loaded.Issues );
    }

    [Fact]
    public void ASaveThatWouldEncodePastTheLimitIsRefusedAndKeepsThePreviousFile( )
    {
        var paths = Paths;
        var store = new ConfigurationStore( paths );
        Assert.True( store.Save( new( ) )
            .Success );

        // Each é is 2 bytes of raw UTF-8 but 6 once the writer escapes it as é, so a file well within the limit encodes past it.
        var family = new string( 'é', 180_000 );
        File.WriteAllText( paths.Config, File
            .ReadAllText( paths.Config )
            .Replace( "\"fontFamily\": \"Sans\"", "\"fontFamily\": \"" + family + "\"" ) );

        var previous = File.ReadAllBytes( paths.Config );
        Assert.InRange( previous.Length, 0, StorageLimits.ConfigBytes / 2 );
        var loaded = store.Load( );
        Assert.Empty( loaded.Issues );
        Assert.Equal( family, loaded.Config.Drawing.FontFamily );

        var changed = loaded with { Config = loaded.Config with { Drawing = loaded.Config.Drawing with { FontFamily = family + "x" } } };
        Assert.Equal( SettingsError.TooLarge, store.SaveSnapshot( changed )
            .Error );

        Assert.Equal( previous, File.ReadAllBytes( paths.Config ) );
        var reloaded = new ConfigurationStore( paths ).Load( );
        Assert.Empty( reloaded.Issues );
        Assert.Equal( family, reloaded.Config.Drawing.FontFamily );
    }

    [Fact]
    public void ALosslessEditCannotGrowTheAuthoredDocumentPastItsReadLimit( )
    {
        var paths = Paths;
        Directory.CreateDirectory( Path.GetDirectoryName( paths.Config )! );
        File.WriteAllText( paths.Config, "{\"session\":{\"save\":true},\"future\":true}" );
        PadTo( paths.Config, StorageLimits.ConfigBytes );
        var previous = File.ReadAllBytes( paths.Config );
        var store = new ConfigurationStore( paths );
        var loaded = store.Load( );
        var saved = loaded with { Config = loaded.Config with { Session = loaded.Config.Session with { Save = false } } };
        Assert.Equal( SettingsError.TooLarge, store.SaveSnapshot( saved ).Error );
        Assert.Equal( previous, File.ReadAllBytes( paths.Config ) );
        Assert.Empty( Directory.GetFiles( Path.GetDirectoryName( paths.Config )!, "*.bak" ) );
    }

    [Fact]
    public void OversizedUiPreferencesAreRefusedTypedAndKept( )
    {
        var paths = Paths;
        var authored = new ToolbarConfig( );
        Sparse( paths.Ui, StorageLimits.UiPreferencesBytes + 1 );
        var store = new UiPreferencesStore( paths, authored );

        var before = GC.GetAllocatedBytesForCurrentThread( );
        var loaded = store.Load( );
        var allocated = GC.GetAllocatedBytesForCurrentThread( ) - before;

        Assert.Equal( SettingsError.TooLarge, loaded.Error );
        Assert.False( loaded.Restored );
        Assert.InRange( allocated, 0, StorageLimits.UiPreferencesBytes - 1 );
        var moved = authored with { PositionX = 0.25f };
        Assert.Equal( SettingsError.TooLarge, store.Save( moved )
            .Error );

        Assert.Equal( StorageLimits.UiPreferencesBytes + 1, new FileInfo( paths.Ui ).Length );
    }

    [Fact]
    public void UiPreferencesAtTheirLimitAreRestored( )
    {
        var paths = Paths;
        var authored = new ToolbarConfig( );
        var moved = authored with { PositionX = 0.25f };
        Assert.True( new UiPreferencesStore( paths, authored ).Save( moved )
            .Success );

        PadTo( paths.Ui, StorageLimits.UiPreferencesBytes );

        var restored = new UiPreferencesStore( paths, authored ).Load( );

        Assert.True( restored.Restored );
        Assert.Equal( 0.25f, restored.Toolbar.PositionX );
    }

    private static void Sparse( string path, long length )
    {
        Directory.CreateDirectory( Path.GetDirectoryName( path )! );
        using var stream = new FileStream( path, FileMode.CreateNew, FileAccess.Write );
        stream.SetLength( length );
    }

    private static void PadTo( string path, long length )
    {
        var current = new FileInfo( path ).Length;
        Assert.InRange( current, 0, length );
        using var stream = new FileStream( path, FileMode.Append, FileAccess.Write );
        var spaces = new byte[64 * 1024];
        spaces
            .AsSpan( )
            .Fill( ( byte ) ' ' );

        while ( current < length )
        {
            var count = ( int ) Math.Min( spaces.Length, length - current );
            stream.Write( spaces, 0, count );
            current += count;
        }
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
