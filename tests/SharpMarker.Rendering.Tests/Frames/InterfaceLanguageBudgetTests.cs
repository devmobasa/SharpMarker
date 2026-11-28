using System.Diagnostics;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Rendering.Tests;

/// <summary>Stable text-cache gates use the shipped command catalogue. Full frame timings remain measurements.</summary>
public sealed class InterfaceLanguageBudgetTests( ITestOutputHelper output )
{
    [Theory]
    [InlineData( false, false )]
    [InlineData( true, false )]
    [InlineData( false, true )]
    [InlineData( true, true )]
    [Trait( "Category", "Performance" )]
    public void WarmEnglishAndChineseCatalogueLayoutsAllocateNothingAndStayWithinFiveMilliseconds( bool chinese, bool fixture )
    {
        FrameBudget.AssertFits( ( ) => MeasureWarmCatalogueLayouts( chinese, fixture ), output.WriteLine );
    }

    private static FrameBudgetRound MeasureWarmCatalogueLayouts( bool chinese, bool fixture )
    {
        var ui = chinese ? UiText.SimplifiedChinese : UiText.English;
        var commands = new CommandCatalog( new AppConfig( ), ui.Commands, ui.Drag );

        var labels = commands.All
            .SelectMany( Labels )
            .Distinct( )
            .ToArray( );

        using var text = fixture ? new SkiaTextLayoutEngine( ComposerTests.Font( ), fallbackFont: ChineseChromeFixture.Font( ) ) : new( );

        Action layout = ( ) => Layout( text, labels, ui.Language );
        layout( );
        layout( );
        var matches = text.FallbackMatches;
        var bytes = AllocationMeasurement.Minimum( layout );
        var times = new double[LocalNames.Samples];
        for ( var index = 0; index < times.Length; index++ )
        {
            var start = Stopwatch.GetTimestamp( );
            layout( );
            times[index] = Stopwatch.GetElapsedTime( start ).TotalMilliseconds;
        }

        Array.Sort( times );
        Assert.Equal( 0, bytes );
        Assert.Equal( matches, text.FallbackMatches );

        var median = times[times.Length / 2];
        var p95 = times[( int ) Math.Ceiling( times.Length * LocalNames.Percentile ) - 1];

        return new( median is >= 0 and <= LocalNames.WarmLayoutCeilingMs,
            $"{ui.Language}, fixture={fixture}: {labels.Length} labels; median={median:F3} ms; warm={bytes} bytes; " +
            $"p95={p95:F3} ms, max={times[^1]:F3} ms; median budget <= {LocalNames.WarmLayoutCeilingMs} ms" );
    }

    /// <summary>A command's label and, for a toggle, the labels the palette and menus show for each of its states.</summary>
    private static IEnumerable<string> Labels( CommandDef command ) =>
        command.Toggle is { } toggle ? [command.Label, toggle.WhileOff, toggle.WhileOn] : [command.Label];

    private static void Layout( SkiaTextLayoutEngine text, string[] labels, string language )
    {
        foreach ( var label in labels )
        {
            text.Layout( label, LocalNames.Style, null, language );
        }
    }
}

file static class LocalNames
{
    internal const int Samples = 9;

    internal const double WarmLayoutCeilingMs = 5;

    internal const double Percentile = .95;

    internal static readonly TextStyle Style = new( "Sans", 13 );
}
