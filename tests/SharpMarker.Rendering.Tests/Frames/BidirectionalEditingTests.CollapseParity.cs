using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.TestSupport;

namespace SharpMarker.Rendering.Tests;

public sealed partial class BidirectionalEditingTests
{
    private const float CollapseOriginX = 200;

    private const float CollapseOriginY = 150;

    private const float CollapseCoordinateTolerancePixels = .001f;

    private static readonly float?[] CollapseWrapWidths = [null, 40, 64, 100];

    private static readonly KeyCode[] CollapseArrows = [KeyCode.ArrowLeft, KeyCode.ArrowRight];

    private static readonly bool[] CollapseOrientations = [false, true];

    [Theory]
    [InlineData( "ab cd אבג", 1, 3, "b ", KeyCode.ArrowRight, "ab Xcd אבג" )]
    [InlineData( "ab  cd אבג", 1, 4, "b  ", KeyCode.ArrowRight, "ab  Xcd אבג" )]
    [InlineData( "אבג cd", 1, 4, "בג ", KeyCode.ArrowLeft, "אבג Xcd" )]
    public void WrappedDirectionalSelectionKeepsItsSelectedHiddenWhitespace( string value, int start, int end, string selected, KeyCode arrow, string typed )
    {
        using var engine = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ) );
        var app = Editor( engine, value, WrappedWhitespaceWidth );
        var layout = engine.Layout( value, new( "Sans", MultilineFontSize ), WrappedWhitespaceWidth );
        Assert.NotEmpty( layout.Lines[0].Spans );
        Assert.Equal( end, layout.Lines[1].Offset );
        app.Handle( new TextSelectionChanged( 1, start, end ) );
        Assert.Equal( selected, CopySelection( app ).Text );
        Key( app, arrow );

        AssertMultilineCollapsedCaret( app, layout.Lines[1], end, alternative: false );
        app.Handle( new TextCommit( 20, "X", 0, 0 ) );
        Assert.Equal( typed, app.Router.TextInput!.Text );
    }

    [Fact]
    public void LogicalLtrSelectionsMatchTheirEndpointsAcross5856CollapseCases( )
    {
        using var engine = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ) );
        var failures = new List<string>( );
        var count = 0;
        foreach ( var sample in LogicalCollapseSamples( ) )
        {
            foreach ( var wrap in CollapseWrapWidths )
            {
                var app = Editor( engine, sample.Text, wrap );
                var layout = engine.Layout( sample.Text, new( "Sans", MultilineFontSize ), wrap );
                count += ExerciseLogicalCollapseRanges( app, layout, sample.Text, sample.LatinLength, failures );
            }
        }

        Assert.Equal( 5856, count );
        var examples = string.Join( "\n", failures.Take( 10 ) );
        Assert.True( failures.Count == 0, $"{failures.Count} collapse mismatches:\n{examples}" );
    }

    private static IEnumerable<(string Text, int LatinLength)> LogicalCollapseSamples( )
    {
        foreach ( var value in new[] { "ab cd", "ab  cd", "ab cd ef", "a b c d", "ab\tcd", "ab\ncd", "ab\n\ncd", "\nab cd\n", "abcd ef ", "a  b c" } )
        {
            yield return (value, value.Length);
        }

        foreach ( var prefix in new[] { "ab cd ", "ab  cd ", "ab cd ef ", "a b c d " } )
        {
            yield return (prefix + "אבג", prefix.Length);
        }
    }

    private static int ExerciseLogicalCollapseRanges( InteractionController app, TextLayout layout, string text, int limit, List<string> failures )
    {
        var count = 0;
        for ( var start = 0; start < limit; start++ )
        {
            for ( var end = start + 1; end <= limit; end++ )
            {
                foreach ( var reversed in CollapseOrientations )
                {
                    foreach ( var arrow in CollapseArrows )
                    {
                        VerifyLogicalCollapse( app, layout, text, new( start, end, reversed, arrow ), failures );
                        count++;
                    }
                }
            }
        }

        return count;
    }

    private static void VerifyLogicalCollapse( InteractionController app, TextLayout layout, string text, LogicalCollapseCase scenario, List<string> failures )
    {
        var anchor = scenario.Reversed ? scenario.End : scenario.Start;
        var caret = scenario.Reversed ? scenario.Start : scenario.End;
        app.Handle( new TextSelectionChanged( 1, anchor, caret ) );
        Key( app, scenario.Arrow );

        // LTR selections collapse to their logical endpoint. An unspecified wrap side belongs to the following line.
        var expectedOffset = scenario.Arrow == KeyCode.ArrowLeft ? scenario.Start : scenario.End;
        var line = layout.Lines.Last( row => row.Offset <= expectedOffset );
        var stop = line.Carets.Single( boundary => boundary.Offset == expectedOffset );
        var expectedPoint = new Point2( CollapseOriginX + stop.X, CollapseOriginY + line.Top + line.Height / 2 );
        var actual = app.Router.TextInput!;
        if ( IsExpectedLogicalCollapse( actual, text, expectedOffset, expectedPoint ) )
        {
            return;
        }

        failures.Add( $"text='{text}', lines={layout.Lines.Length}, {scenario}, expected={expectedOffset}@{expectedPoint}, " +
            $"actual={actual.Caret}@{actual.CursorRect.Center}" );
    }

    private static bool IsExpectedLogicalCollapse( TextInputSnapshot actual, string text, int offset, Point2 point ) =>
        actual.Text == text && actual.Caret == offset && actual.Anchor == offset &&
        MathF.Abs( actual.CursorRect.Center.X - point.X ) < CollapseCoordinateTolerancePixels &&
        MathF.Abs( actual.CursorRect.Center.Y - point.Y ) < CollapseCoordinateTolerancePixels;

    private readonly record struct LogicalCollapseCase( int Start, int End, bool Reversed, KeyCode Arrow );
}
