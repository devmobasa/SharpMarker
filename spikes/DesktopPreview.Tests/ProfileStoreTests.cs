using System.Text.Json;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Services.Styles;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class ProfileStoreTests
{
    [Fact]
    public void ProfileRefusesAnExternalConfigurationChangeInsteadOfReplacingIt( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var profile = new PreviewProfile( directory.Root );
        profile.Load( );
        var save = profile.PrepareConfig( new( ) );
        var external = """{"toolbar":{"rememberState":false}}""";
        File.WriteAllText( profile.ConfigPath, external );

        Assert.Throws<PreviewNoticeException>( save );
        Assert.Equal( external, File.ReadAllText( profile.ConfigPath ) );
    }

    [Fact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public void ProfileUsesSharedUiFingerprintAndPreservesDamagedBytesBeforeRepair( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        File.WriteAllText( directory.File( "ui.json" ), "{broken" );
        var profile = new PreviewProfile( directory.Root );
        profile.Load( );

        profile.PrepareToolbar( PreviewProfile.DefaultConfig.Toolbar with { Layout = ToolbarLayout.Advanced } )( );

        Assert.Equal( "{broken", File.ReadAllText( directory.File( "ui.json.damaged" ) ) );
        var document = JsonSerializer.Deserialize( File.ReadAllBytes( profile.UiPath ), ConfigJson.Default.UiPreferenceDocument )!;
        Assert.NotEmpty( document.BaseFingerprint );
        Assert.Equal( ToolbarLayout.Advanced, new PreviewProfile( directory.Root ).Load( ).Toolbar.Layout );
    }

    [Fact]
    public void DarwinStyleStorePublishesAndDetectsAStaleWriter( )
    {
        Assert.SkipUnless( OperatingSystem.IsMacOS( ), "Darwin shared style store regression." );
        using var directory = new PreviewTemporaryDirectory( );
        var path = directory.File( "styles.json" );
        var first = new StyleLibraryStore( path );
        first.Load( );
        Assert.True( first.Save( StyleLibrary.BuiltIns ).Success );
        var snapshot = first.Load( );
        var second = new StyleLibraryStore( path );
        var next = second.Load( ).Value!;
        var changed = next with { Palettes = next.Palettes.SetItem( 0, next.Palettes[0] with { Name = ChangedPalette } ) };
        Assert.True( second.Save( changed ).Success );
        Assert.Equal( SettingsError.Conflict, first.Save( snapshot.Value!, snapshot.Version ).Error );
        Assert.Equal( ChangedPalette, new StyleLibraryStore( path ).Load( ).Value!.Palettes[0].Name );
        if ( OperatingSystem.IsMacOS( ) )
        {
            Assert.Equal( UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode( path ) );
        }
    }

    private const string ChangedPalette = "Darwin palette";
}
