using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class TextGraphemeTests
{
    [Theory]
    [InlineData( "e\u0301" )]
    [InlineData( "👩‍👩‍👧‍👦" )]
    [InlineData( "🇩🇪" )]
    public void BackspaceRemovesTheWholePreviousGrapheme( string grapheme )
    {
        var s = Draft( )
            .Text( "keep" + grapheme )
            .Key( TestKeys.Backspace )
            .Key( TestKeys.Enter );

        Assert.Equal( "keep", Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) )
            .Text );
    }

    [Theory]
    [InlineData( "क\u094d", "क" )]
    [InlineData( "क\u093f", "क" )]
    [InlineData( "e\u0301", "e" )]
    [InlineData( "a😀", "a" )]
    public void ImeDeletionHonoursItsCountInsideAClusterAndOnlyRoundsSurrogateBoundaries( string input, string expected )
    {
        var s = Draft( )
            .Text( "keep" + input )
            .Text( "", deleteBefore: 1 )
            .Key( TestKeys.Enter );

        Assert.Equal( "keep" + expected, Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) )
            .Text );
    }

    [Fact]
    public void TheTextLimitAcceptsTheFittingPrefixWithoutSplittingTheFollowingEmoji( )
    {
        var prefix = new string( 'a', 9996 );
        var s = Draft( )
            .Text( prefix )
            .Text( "x👩‍👧" )
            .Key( TestKeys.Enter );

        Assert.Equal( prefix + "x", Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) )
            .Text );
    }

    [Fact]
    public void NothingFittingAtTheTextLimitDoesNotDestroyTheExistingLastCluster( )
    {
        var text = new string( 'a', 9999 ) + "e";
        var s = Draft( )
            .Text( text )
            .Text( "\u0301" )
            .Key( TestKeys.Enter );

        Assert.Equal( text, Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) )
            .Text );
    }

    private static Scenario Draft( ) => Scenario
        .Start( )
        .Command( CommandNames.EnterTextMode )
        .Press( 200, 200 )
        .Release( );
}
