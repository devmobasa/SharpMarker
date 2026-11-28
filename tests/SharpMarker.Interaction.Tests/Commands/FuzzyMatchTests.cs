namespace SharpMarker.Interaction.Tests;

/// <summary>A query word nearly names a caption by a one-edit typo of one of its words, or by its scalars in order within a short span.</summary>
public sealed partial class FuzzyMatchTests
{
    [Theory]
    [InlineData( "rectangel", "rectangle" )]
    [InlineData( "recatngle", "rectangle" )]
    [InlineData( "hihglight", "highlight" )]
    [InlineData( "screnshot", "screenshot" )]
    [InlineData( "whitebaord", "whiteboard" )]
    public void AOneEditTypoOfAWholeWordMatches( string query, string word )
    {
        Assert.True( IsTypo( query, word ) );
    }

    [Theory]
    [InlineData( "rectag", "rectangle" )]
    [InlineData( "rectagn", "rectangle" )]
    [InlineData( "rectagnl", "rectangle" )]
    [InlineData( "rectxn", "rectangle" )]
    [InlineData( "robb", "roberto" )]
    [InlineData( "hihglight", "highlighter" )]
    public void AOneEditTypoOfAWordBeingTypedMatchesWhenItEndsInAMatchOrASwap( string query, string word )
    {
        Assert.True( IsTypo( query, word ) );
    }

    [Theory]
    [InlineData( "rectx", "rectangle" )]
    [InlineData( "robx", "roberto" )]
    [InlineData( "xectangle", "rectangle" )]
    [InlineData( "rct", "rect" )]
    [InlineData( "rectanglexy", "rectangle tool" )]
    [InlineData( "rectangle", "rectangulars" )]
    public void NoOtherTypoMatches( string query, string caption )
    {
        Assert.False( IsTypo( query, caption ) );
    }

    [Fact]
    public void ATypoNamesTheWordItMatches( )
    {
        Assert.True( FuzzyMatch.TryFindTypo( Scalars( "rectangel" ), FuzzyMatch.Fold( "Draw a Rectangle" ), out var start, out var length ) );
        Assert.Equal( 7, start );
        Assert.Equal( 9, length );
    }

    [Fact]
    public void TheExampleTakesTheEarlierOfTwoEqualEnds( )
    {
        Assert.Equal( 60, Subsequence( "abc", "a bxcbc" ) );
        Assert.Equal( [0, 2, 4], Trace( "abc", "a bxcbc" ) );
    }

    [Fact]
    public void ALaterWordStartWinsWhenItsSpanScoresHigher( )
    {
        Assert.Equal( 75, Subsequence( "sta", "set status" ) );
        Assert.Equal( [4, 5, 6], Trace( "sta", "set status" ) );
    }

    [Fact]
    public void RepeatedLettersTakeTheBestScoringPredecessor( )
    {
        Assert.Equal( 51, Subsequence( "aaa", "a banana" ) );
        Assert.Equal( [0, 3, 5], Trace( "aaa", "a banana" ) );
        Assert.Equal( FuzzyMatch.NoMatch, Subsequence( "aaa", "banana" ) );
    }

    [Fact]
    public void ASpanReachesThreeScalarsPerScalarOfTheWordAndNoFurther( )
    {
        Assert.NotEqual( FuzzyMatch.NoMatch, Subsequence( "abc", "axxxxxxbc" ) );
        Assert.Equal( FuzzyMatch.NoMatch, Subsequence( "abc", "axxxxxxxbc" ) );
    }

    [Fact]
    public void AWordOfThirtyTwoScalarsIsTheLongestASubsequenceTakes( )
    {
        var caption = new string( 'a', 40 );

        Assert.Equal( 75, Subsequence( new string( 'a', 32 ), caption ) );
        Assert.Equal( FuzzyMatch.NoMatch, Subsequence( new string( 'a', 33 ), caption ) );
        Assert.Equal( FuzzyMatch.NoMatch, Subsequence( "ab", "ab" ) );
    }

    [Fact]
    public void AScalarBeyondTheBasicPlaneCountsOnce( )
    {
        const string Emoji = "\U0001F600";
        var caption = "a" + string.Concat( Enumerable.Repeat( Emoji, 6 ) ) + "bc";

        Assert.Equal( 9, Scalars( caption ).Length );
        Assert.NotEqual( FuzzyMatch.NoMatch, Subsequence( "abc", caption ) );
        Assert.True( IsTypo( "ab" + Emoji + "d", "ab" + Emoji + "cd" ) );
    }

    [Fact]
    public void ACombiningMarkIsAScalarOfItsOwn( )
    {
        const string Cafe = "Café";

        Assert.Equal( 5, Scalars( Cafe ).Length );
        Assert.True( IsTypo( "cafe", Cafe ) );
        Assert.Equal( [0, 2, 3], Trace( "cfe", Cafe + " tool" ) );
    }

    [Fact]
    public void FoldingLowercasesEachScalar( )
    {
        Assert.Equal( Scalars( "rectangle tool" ), Scalars( "RECTANGLE Tool" ) );
    }

    [Fact]
    public void OnlyTheFirstHundredAndTwentyEightScalarsAreRead( )
    {
        var padding = new string( 'a', FuzzyMatch.CaptionScalars );

        Assert.Equal( FuzzyMatch.CaptionScalars, Scalars( padding + " rectangle" ).Length );
        Assert.False( IsTypo( "rectangel", padding + " rectangle" ) );
        Assert.Equal( FuzzyMatch.NoMatch, Subsequence( "rct", padding + " rectangle" ) );
    }

    [Fact]
    public void AWordTheCutRunsThroughCountsOnlyAsAPrefix( )
    {
        var padding = new string( 'a', FuzzyMatch.CaptionScalars - 10 );

        // Whole, the word is "rectangle". When the caption runs on to "rectangles", the cut leaves "rectangle" as part of a longer word,
        // which a typo at its very end cannot name.
        Assert.True( IsTypo( "rectanglx", padding + " rectangle" ) );
        Assert.True( FuzzyMatch.Fold( padding + " rectangles" ).WordCut );
        Assert.False( IsTypo( "rectanglx", padding + " rectangles" ) );
        Assert.True( IsTypo( "rectangel", padding + " rectangles" ) );
        Assert.False( FuzzyMatch.Fold( padding + " rectangl tool" ).WordCut );
    }

    [Theory]
    [InlineData( "rectangel", true )]
    [InlineData( "shpen", true )]
    [InlineData( "#ff0001", false )]
    [InlineData( "ff#", false )]
    [InlineData( "矩形", false )]
    [InlineData( "pen矩", false )]
    public void AWordWithACjkScalarOrAHashIsNotMatchedFuzzily( string token, bool eligible )
    {
        Assert.Equal( eligible, FuzzyMatch.IsEligible( token ) );
    }

    private static int[] Scalars( string text ) => FuzzyMatch.Fold( text ).Scalars;

    private static bool IsTypo( string query, string caption ) => FuzzyMatch.TryFindTypo( Scalars( query ), FuzzyMatch.Fold( caption ), out _, out _ );

    private static int Subsequence( string query, string caption ) =>
        FuzzyMatch.Subsequence( Scalars( query ), Scalars( caption ), new int[FuzzyMatch.ScratchLength] );

    private static int[] Trace( string query, string caption )
    {
        var positions = new int[Scalars( query ).Length];
        Assert.True( FuzzyMatch.TryTraceSubsequence( Scalars( query ), Scalars( caption ), positions ) );

        return positions;
    }
}
