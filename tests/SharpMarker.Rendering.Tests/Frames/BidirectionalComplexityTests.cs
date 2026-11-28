using Avalonia.Media.TextFormatting.Unicode;
using SharpMarker.Rendering.Bidi;
using SharpMarker.TestSupport;

namespace SharpMarker.Rendering.Tests;

public sealed class BidirectionalComplexityTests
{
    [Fact]
    public void GraphemeBoundariesAreConsumedOnceAcrossShapingClusters( )
    {
        const int clusterCount = 2048;
        var source = Enumerable.Range( 0, clusterCount + 1 ).ToArray( );
        var boundaries = new CountingBoundaries( source );
        var cursor = 0;
        for ( var cluster = 0; cluster < clusterCount; cluster++ )
        {
            var stops = DirectionalCarets.ClusterStops( boundaries, ref cursor, cluster, cluster + 1 );
            Assert.Equal( [cluster, cluster + 1], stops );
        }

        Assert.InRange( boundaries.Reads, clusterCount, clusterCount * 4L );
    }

    [Theory]
    [InlineData( 1024 )]
    [InlineData( 4096 )]
    public void WeakNumberResolutionReadsEachClassOnlyALinearNumberOfTimes( int length )
    {
        var types = new BidiClass[length];
        types[0] = BidiClass.ArabicLetter;
        Array.Fill( types, BidiClass.EuropeanNumber, 1, length - 1 );
        var algorithm = new BidiAlgorithm( );
        algorithm.Process( types, new BidiPairedBracketType[length], new int[length], 1, false, false, false, null );

        Assert.InRange( algorithm.WeakRuleClassChecks, 0, length * 2L );
    }

    [Fact]
    public void CompleteMixedRunLayoutDeduplicatesCaretCandidatesLinearly( )
    {
        const int characterCount = 10_000;
        var text = string.Concat( Enumerable.Repeat( "אa", characterCount / 2 ) );
        var comparisons = 0L;
        using var engine = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ) );
        engine.DirectionalCaretComparisonObserver = count => comparisons += count;

        var layout = engine.Layout( text, new( "Sans", 24 ), null );

        Assert.Single( layout.Lines );
        Assert.Equal( characterCount, layout.Lines[0].Spans.Length );
        Assert.InRange( comparisons, 0, characterCount * 4L );
    }

    private sealed class CountingBoundaries( int[] values ) : IReadOnlyList<int>
    {
        internal long Reads { get; private set; }

        public int Count => values.Length;

        public int this[int index]
        {
            get
            {
                Reads++;

                return values[index];
            }
        }

        public IEnumerator<int> GetEnumerator( )
        {
            for ( var index = 0; index < Count; index++ )
            {
                yield return this[index];
            }
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator( ) => GetEnumerator( );
    }
}
