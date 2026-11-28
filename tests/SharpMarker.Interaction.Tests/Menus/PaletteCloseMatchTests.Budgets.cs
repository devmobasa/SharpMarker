using System.Diagnostics;
using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class PaletteCloseMatchTests( ITestOutputHelper output )
{
    private const int WarmPairs = 50;

    private const int MeasuredPairs = 100;

    private const int MeasurementSamples = 3;

    private const int FontCount = 1000;

    /// <summary>The managed bytes one warmed clear and query pair may allocate when the palette falls back to close matches.</summary>
    private const int CloseMatchBytesPerPair = 128_000;

    /// <summary>One frame at 60 Hz: the rows a key brings are ready before the next frame.</summary>
    private const double CloseMatchPairLimitMs = 16;

    /// <summary>
    /// A warmed clear and query pair, with a thousand fonts and the whole catalogue, for a typo and for a word that starts many spans and
    /// misses: today's search finds nothing, so the close matches are searched, and the heading shows that they were.
    /// </summary>
    [Theory]
    [InlineData( "rectangel" )]
    [InlineData( "ttte" )]
    public void AWarmedQueryThatFallsBackToCloseMatchesHasBoundedAllocation( string query )
    {
        var (s, surface, clear, typed) = Warmed( query );
        var bytes = long.MaxValue;
        for ( var sample = 0; sample < MeasurementSamples; sample++ )
        {
            var before = GC.GetAllocatedBytesForCurrentThread( );
            Type( surface, clear, typed );
            bytes = Math.Min( bytes, GC.GetAllocatedBytesForCurrentThread( ) - before );
        }

        output.WriteLine( $"{query}: {bytes / MeasuredPairs} bytes per clear/query pair" );
        Assert.Equal( Heading, Rows( s )[0].Label );
        Assert.InRange( bytes / MeasuredPairs, 1, CloseMatchBytesPerPair );
    }

    /// <summary>The same warmed pairs, timed: a measurement on this machine, not a desktop latency guarantee.</summary>
    [Theory]
    [InlineData( "rectangel" )]
    [InlineData( "ttte" )]
    [Trait( "Category", "Performance" )]
    public void AWarmedQueryThatFallsBackToCloseMatchesIsReadyWithinAFrame( string query )
    {
        var (s, surface, clear, typed) = Warmed( query );
        var watch = Stopwatch.StartNew( );
        Type( surface, clear, typed );
        watch.Stop( );

        var milliseconds = watch.Elapsed.TotalMilliseconds / MeasuredPairs;
        output.WriteLine( $"{query} with {FontCount} fonts: {milliseconds:F3} ms per clear/query pair" );
        Assert.Equal( Heading, Rows( s )[0].Label );
        Assert.InRange( milliseconds, 0, CloseMatchPairLimitMs );
    }

    private static (Scenario Scenario, ISurface Surface, KeyEvent Clear, TextCommit Typed) Warmed( string query )
    {
        var s = Ready( ).Command( CommandNames.OpenCommandPalette );
        s.App.ConfigureFonts( new( Enumerable.Range( 0, FontCount ).Select( index => new FontFamily( "Lecture Sans " + index ) ) ) );
        s.App.Build( );

        var surface = s.App.State.Surfaces.Items.Single( item => item.Id.Value == TestSurfaceNames.Palette );
        var typed = new TextCommit( 0, query, 0, 0 );
        var clear = new KeyEvent( 0, KeyCode.U, "", true, false, Modifiers.Ctrl );
        for ( var pair = 0; pair < WarmPairs; pair++ )
        {
            surface.Handle( clear );
            surface.Handle( typed );
        }

        return (s, surface, clear, typed);
    }

    private static void Type( ISurface surface, KeyEvent clear, TextCommit typed )
    {
        for ( var pair = 0; pair < MeasuredPairs; pair++ )
        {
            surface.Handle( clear );
            surface.Handle( typed );
        }
    }
}
