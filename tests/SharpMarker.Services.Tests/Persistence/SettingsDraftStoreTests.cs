using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;
using SharpMarker.Services.Styles;

namespace SharpMarker.Services.Tests;

/// <summary>The draft file of unsaved Settings edits: what it carries, who may read it, and which settings file it belongs to.</summary>
public sealed class SettingsDraftStoreTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "sm-settings-draft-" );

    private AppPaths Paths => new( _root.FullName, _root.FullName, _root.FullName, _root.FullName );

    public void Dispose( ) => _root.Delete( true );

    [Fact]
    public void ADraftComesBackWithItsValuesAndTheVersionsTheyWereEditedFrom( )
    {
        var config = new AppConfig( ) with { Drawing = new DrawingConfig( ) with { DefaultThickness = 17 } };
        var library = StyleLibrary.BuiltIns with { Palettes = StyleLibrary.BuiltIns.Palettes.Add( new( "Drafted", [new Rgba( 1, 2, 3 )] ) ) };
        var store = new SettingsDraftStore( Paths, Paths.Config );

        Assert.True( store.Save( new( new( config, new( Paths.Config, "config-version" ) ), new( library, new( Paths.Styles, "styles-version" ) ) ) )
            .Success );

        var draft = new SettingsDraftStore( Paths, Paths.Config ).Load( );

        Assert.NotNull( draft );
        Assert.Equal( ConfigurationStore.Format( config ), ConfigurationStore.Format( draft.Config!.Value ) );
        Assert.Equal( new( Paths.Config, "config-version" ), draft.Config.Version );
        Assert.Equal( "Drafted", draft.Styles!.Value.Palettes[^1].Name );
        Assert.Equal( new( Paths.Styles, "styles-version" ), draft.Styles.Version );
    }

    [Fact]
    public void ANewDraftReplacesAnEarlierOneThatAnotherWindowWrote( )
    {
        var first = new SettingsDraftStore( Paths, Paths.Config );
        var second = new SettingsDraftStore( Paths, Paths.Config );
        Assert.Null( first.Load( ) );
        Assert.True( second.Save( Draft( 5 ) ).Success );

        Assert.True( first.Save( Draft( 9 ) ).Success );

        Assert.Equal( 9, second.Load( )!.Config!.Value.Drawing.DefaultThickness );
    }

    [Fact]
    public void OnlyTheUserMayReadTheDraft( )
    {
        if ( OperatingSystem.IsWindows( ) )
        {
            return;
        }

        var store = new SettingsDraftStore( Paths, Paths.Config );
        Assert.True( store.Save( Draft( 5 ) ).Success );

        Assert.Equal( UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode( store.FilePath ) );
    }

    [Fact]
    public void AnotherSettingsFileHasADraftOfItsOwn( )
    {
        var own = new SettingsDraftStore( Paths, Paths.Config );
        var custom = new SettingsDraftStore( Paths, Path.Combine( _root.FullName, "custom.json" ) );
        Assert.True( custom.Save( Draft( 5 ) ).Success );

        Assert.Null( own.Load( ) );
        Assert.NotNull( custom.Load( ) );
    }

    [Theory]
    [InlineData( "{ not json" )]
    [InlineData( "{\"schemaVersion\":1,\"config\":{\"path\":\"a\",\"fingerprint\":\"b\",\"value\":{\"unknown\":1}}}" )]
    [InlineData( "{\"schemaVersion\":99}" )]
    [InlineData( "{\"schemaVersion\":1}" )]
    public void ADraftThatCannotBeReadIsNotOfferedAndStaysOnDisk( string text )
    {
        var store = new SettingsDraftStore( Paths, Paths.Config );
        Directory.CreateDirectory( Path.GetDirectoryName( store.FilePath )! );
        File.WriteAllText( store.FilePath, text );

        Assert.Null( store.Load( ) );
        Assert.Equal( text, File.ReadAllText( store.FilePath ) );
    }

    [Fact]
    public void ADeletedDraftIsGoneAndDeletingNoneIsNoFailure( )
    {
        var store = new SettingsDraftStore( Paths, Paths.Config );
        Assert.True( store.Delete( ).Success );
        Assert.True( store.Save( Draft( 5 ) ).Success );

        Assert.True( store.Delete( ).Success );

        Assert.False( File.Exists( store.FilePath ) );
        Assert.Null( store.Load( ) );
    }

    private SettingsDraft Draft( float thickness )
    {
        var config = new AppConfig( ) with { Drawing = new DrawingConfig( ) with { DefaultThickness = thickness } };

        return new( new( config, new( Paths.Config, "version" ) ), null );
    }
}
