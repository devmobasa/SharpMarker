using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class FuzzyMatchTests( ITestOutputHelper output )
{
    private const int WarmPasses = 20;

    private const int MeasuredPasses = 50;

    private const int MeasurementSamples = 5;

    /// <summary>Enough word starts that the gate scores many spans, not a cheap miss.</summary>
    private const int DenseWordStarts = 80;

    /// <summary>
    /// "ttte" starts many spans, since many words start with "t", and most of them end in a miss: the costliest kind of word the rules
    /// read. Matching it against every caption of the real catalogue, in both languages, puts nothing on the heap.
    /// </summary>
    [Fact]
    public void ADenseWordAgainstEveryCaptionOfTheCatalogueAllocatesNothing( )
    {
        var captions = CatalogueCaptions( );
        var token = Scalars( "ttte" );
        var scratch = new int[FuzzyMatch.ScratchLength];
        for ( var pass = 0; pass < WarmPasses; pass++ )
        {
            MatchAll( captions, token, scratch );
        }

        var bytes = long.MaxValue;
        for ( var sample = 0; sample < MeasurementSamples; sample++ )
        {
            var before = GC.GetAllocatedBytesForCurrentThread( );
            for ( var pass = 0; pass < MeasuredPasses; pass++ )
            {
                MatchAll( captions, token, scratch );
            }

            bytes = Math.Min( bytes, GC.GetAllocatedBytesForCurrentThread( ) - before );
        }

        var starts = captions.Sum( caption => WordStartsWith( caption, token[0] ) );
        output.WriteLine( $"{captions.Length} captions, {starts} word starts with t, {MatchAll( captions, token, scratch )} matches: {bytes} bytes" );
        Assert.True( starts >= DenseWordStarts, $"{starts} word starts" );
        Assert.Equal( 0, bytes );
    }

    private static int MatchAll( FoldedText[] captions, int[] token, int[] scratch )
    {
        var matches = 0;
        foreach ( var caption in captions )
        {
            if ( FuzzyMatch.Subsequence( token, caption.Scalars, scratch ) != FuzzyMatch.NoMatch )
            {
                matches++;
            }

            if ( FuzzyMatch.TryFindTypo( token, caption, out _, out _ ) )
            {
                matches++;
            }
        }

        return matches;
    }

    private static int WordStartsWith( FoldedText caption, int scalar ) => Enumerable
        .Range( 0, caption.Scalars.Length )
        .Count( index => caption.Scalars[index] == scalar && FuzzyMatch.IsWordStart( caption.Scalars, index ) );

    /// <summary>Every label, English label and toggle caption of the catalogue, in English and Chinese.</summary>
    private static FoldedText[] CatalogueCaptions( )
    {
        var english = Scenario.Start( ).App.Commands.All;
        var chinese = Scenario.Start( uiText: UiText.SimplifiedChinese ).App.Commands.All;

        return english
            .Concat( chinese )
            .SelectMany( Captions )
            .Distinct( )
            .Select( FuzzyMatch.Fold )
            .ToArray( );
    }

    private static IEnumerable<string> Captions( CommandDef command )
    {
        yield return command.Label;
        yield return command.Specification.Label;

        foreach ( var toggle in new[] { command.Toggle, command.Specification.Toggle }.OfType<ToggleLabels>( ) )
        {
            yield return toggle.WhileOff;
            yield return toggle.WhileOn;
        }
    }
}
