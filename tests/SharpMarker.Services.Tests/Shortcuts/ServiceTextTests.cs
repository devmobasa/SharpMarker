using SharpMarker.Services.Shortcuts;

namespace SharpMarker.Services.Tests;

public sealed class ServiceTextTests
{
    [Fact]
    public void PortalDescriptionsCoverExactlyTheFiveProtocolIdentities( )
    {
        var expected = new[] { "toggle-overlay", "toggle-passthrough", "draw-hold", "draw-toggle", "draw-stroke" };
        Assert.Equal( expected.Order( ), ServiceText.English.Shortcuts.Keys.Order( ) );
        Assert.Equal( "Draw while held, in passthrough", ServiceText.English.Shortcuts["draw-hold"] );
        var pseudo = new EnglishServiceText( static text => "[!! " + text + " !!]" );
        Assert.Equal( "[!! Draw while held, in passthrough !!]", pseudo.Shortcuts["draw-hold"] );
        Assert.Equal( "Draw while held, in passthrough", ServiceText.English.Shortcuts["draw-hold"] );
    }
}
