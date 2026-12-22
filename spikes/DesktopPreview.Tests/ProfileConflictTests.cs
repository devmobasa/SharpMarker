using SharpMarker.Config;
using SharpMarker.Services.Styles;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class ProfileConflictTests
{
    [Fact]
    public void StalePreviewWritesCannotReplaceExternalConfigOrStyles( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var profile = new PreviewProfile( directory.Root );
        profile.Load( );
        var configWrite = profile.PrepareConfig( new( ) { Toolbar = new( ) { PositionY = 0.22f } } );
        var styleWrite = profile.PrepareStyles( StyleLibrary.BuiltIns );
        var external = new PreviewProfile( directory.Root );
        external.Load( );
        external.PrepareConfig( new( ) { Toolbar = new( ) { PositionY = 0.33f } } )( );
        var library = StyleLibrary.BuiltIns;
        library = library with { Presets = library.Presets.SetItem( 0, library.Presets[0] with { Name = "External preset" } ) };
        external.PrepareStyles( library )( );

        Assert.Throws<PreviewNoticeException>( configWrite );
        Assert.Throws<PreviewNoticeException>( styleWrite );
        var loaded = profile.Load( );
        Assert.Equal( 0.33f, loaded.Authored.Toolbar.PositionY );
        Assert.Equal( "External preset", loaded.Styles.Presets[0].Name );
    }
}
