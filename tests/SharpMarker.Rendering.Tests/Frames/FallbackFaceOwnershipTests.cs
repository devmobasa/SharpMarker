using SharpMarker.Domain;
using SharpMarker.Rendering;

namespace SharpMarker.Rendering.Tests;

public sealed class FallbackFaceOwnershipTests
{
    [Fact]
    public void HundredsOfCjkFallbackCharactersShareResolvedFacesAndStayUsable( )
    {
        using var layout = new SkiaTextLayoutEngine( );
        var style = new TextStyle( "Liberation Sans", 20 );
        var text = string.Concat( Enumerable
            .Range( 0x4e00, 600 )
            .Select( char.ConvertFromUtf32 ) );

        var first = layout.Layout( text, style, null );
        Assert.InRange( layout.FaceUsage.Entries, 1, 32 );
        var after = layout.Layout( text + "漢字", style, null );
        Assert.True( after.Size.Width >= first.Size.Width );
        Assert.Equal( first, layout.Layout( text, style, null ) );
    }
}
