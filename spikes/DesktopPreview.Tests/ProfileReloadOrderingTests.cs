namespace SharpMarker.DesktopPreview.Tests;

public sealed class ProfileReloadOrderingTests
{
    [Fact]
    public void AReadCannotAuthorizeAnAlreadyPreparedStaleWrite( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var profile = new PreviewProfile( directory.Root );
        profile.Load( );
        var stale = profile.PrepareConfig( new( ) { Toolbar = new( ) { PositionY = 0.22f } } );
        var external = new PreviewProfile( directory.Root );
        external.Load( );
        external.PrepareConfig( new( ) { Toolbar = new( ) { PositionY = 0.33f } } )( );
        profile.Load( );

        Assert.Throws<PreviewNoticeException>( stale );
        Assert.Equal( 0.33f, profile.Load( ).Authored.Toolbar.PositionY );
    }
}
