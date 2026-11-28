using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

public sealed class TrailingSpaceCaretTests
{
    [Theory]
    [InlineData( "word ", null )]
    [InlineData( "word ", 300f )]
    [InlineData( "word \nnext", null )]
    public void TrailingSpacesAdvanceCaretsExceptAtSoftWrap( string content, float? wrap )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var line = text
            .Layout( content, new( "Sans", 24 ), wrap )
            .Lines[0];

        Assert.True( line.Carets[^1].X > line.Carets[^2].X, "A typed space must advance the caret." );
        var soft = text.Layout( "word next", new( "Sans", 24 ), text.Layout( "word", new( "Sans", 24 ), null )
                                                                    .Size.Width +
                                                                1 );

        Assert.Equal( soft
            .Lines[0]
            .Carets[^2].X, soft
            .Lines[0]
            .Carets[^1].X );
    }
}
