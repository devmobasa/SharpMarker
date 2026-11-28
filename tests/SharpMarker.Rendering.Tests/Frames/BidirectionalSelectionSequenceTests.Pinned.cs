using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.TestSupport;

namespace SharpMarker.Rendering.Tests;

public sealed partial class BidirectionalSelectionSequenceTests
{
    private const int OldBuggyReviewAnchorOffset = 6;

    private static readonly PinnedKey[] HomeAtStart = [Plain( KeyCode.Home )];

    private static readonly PinnedKey[] AtHebrewRun =
    [
        Plain( KeyCode.Home ), Plain( KeyCode.ArrowRight ), Plain( KeyCode.ArrowRight ), Plain( KeyCode.ArrowRight )
    ];

    private static readonly PinnedKey[] EndAtText = [Plain( KeyCode.End )];

    private static readonly PinnedKey[] BeforeHebrewWord =
    [
        ..AtHebrewRun,
        Shift( KeyCode.ArrowRight ), Shift( KeyCode.ArrowRight ), Shift( KeyCode.ArrowRight )
    ];

    private static readonly PinnedKey[] LatinThroughSpace =
    [
        ..HomeAtStart,
        Shift( KeyCode.ArrowRight ), Shift( KeyCode.ArrowRight ), Shift( KeyCode.ArrowRight )
    ];

    private static readonly PinnedKey[] FromEndToHebrew =
    [
        ..EndAtText,
        Plain( KeyCode.ArrowLeft ), Plain( KeyCode.ArrowLeft ), Plain( KeyCode.ArrowLeft )
    ];

    private static readonly PinnedKey[] HebrewFromRightTwo =
    [
        ..FromEndToHebrew,
        Shift( KeyCode.ArrowLeft ), Shift( KeyCode.ArrowLeft )
    ];

    private static readonly PinnedKey[] ReversalToSpace =
    [
        ..AtHebrewRun,
        Shift( KeyCode.ArrowRight ), Shift( KeyCode.ArrowLeft ), Shift( KeyCode.ArrowLeft )
    ];

    private static readonly PinnedKey[] AcrossTwoRuns =
    [
        ..AtHebrewRun,
        Shift( KeyCode.ArrowRight ), Shift( KeyCode.ArrowRight ), Shift( KeyCode.ArrowRight ),
        Shift( KeyCode.ArrowRight ), Shift( KeyCode.ArrowRight ), Shift( KeyCode.ArrowRight ),
        Shift( KeyCode.ArrowRight ), Shift( KeyCode.ArrowRight )
    ];

    private static readonly PinnedSelection[] PinnedSelections =
    [
        new( "Latin first character", "ab אבג cd", [..HomeAtStart, Shift( KeyCode.ArrowRight )], "a", 1, false ),
        new( "Latin word", "ab אבג cd", [..HomeAtStart, Shift( KeyCode.ArrowRight ), Shift( KeyCode.ArrowRight )], "ab", 2, false ),
        new( "Latin word and space", "ab אבג cd", LatinThroughSpace, "ab ", 3, false ),
        new( "Hebrew first visual character", "ab אבג cd", [..AtHebrewRun, Shift( KeyCode.ArrowRight )], "ג", 5, false ),
        new( "Hebrew first two visual characters", "ab אבג cd", [..AtHebrewRun, Shift( KeyCode.ArrowRight ), Shift( KeyCode.ArrowRight )], "בג", 4, false ),
        new( "Hebrew word from the left", "ab אבג cd", BeforeHebrewWord, "אבג", 3, true ),
        new( "Review word extension", "ab אבג cd", [..BeforeHebrewWord, WordShift( KeyCode.ArrowRight )], "אבג cd", 9, false ),
        new( "Latin last character", "ab אבג cd", [..EndAtText, Shift( KeyCode.ArrowLeft )], "d", 8, false ),
        new( "Hebrew first visual character from the right", "ab אבג cd", [..FromEndToHebrew, Shift( KeyCode.ArrowLeft )], "א", 4, false ),
        new( "Hebrew first two visual characters from the right", "ab אבג cd", HebrewFromRightTwo, "אב", 5, false ),
        new( "Reversing selection to the preceding space", "ab אבג cd", ReversalToSpace, " ", 2, false ),
        new( "Two right-to-left runs", TwoRtlRunsText, AcrossTwoRuns, "אבג x דה", 9, true ),
        new( "Review word from clicked alternate", "ab אבג cd", [WordShift( KeyCode.ArrowRight )], "אבג", 3, true, 6 )
    ];

    [Fact]
    public void PinnedVisualSequencesSelectTheirExplicitText( )
    {
        Assert.Equal( 13, PinnedSelections.Length );

        foreach ( var scenario in PinnedSelections )
        {
            using var engine = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ) );
            var app = Editor( engine, scenario.Text );
            var layout = engine.Layout( scenario.Text, new( "Sans", FontSize ), null );
            var line = Assert.Single( layout.Lines );
            if ( scenario.ClickedAlternateOffset is { } clickedOffset )
            {
                var clicked = Assert.Single( line.AlternateCarets, stop => stop.Offset == clickedOffset );
                var timestamp = 0L;
                PlaceCaret( app, new( clicked.Offset, clicked.X ), line, ref timestamp );
            }

            foreach ( var stroke in scenario.Strokes )
            {
                Key( app, stroke.Key, stroke.Modifiers );
            }

            var clusters = VisualClusters( line );
            var selected = RenderedSelectionText( app, scenario.Text, clusters );
            Assert.Equal( scenario.ExpectedText, selected );
            Assert.Equal( scenario.ExpectedOffset, app.Router.TextInput!.Caret );
            var sides = scenario.Alternative ? line.AlternateCarets : line.Carets;
            var expected = Assert.Single( sides, stop => stop.Offset == scenario.ExpectedOffset );
            Assert.Equal( TextOriginX + expected.X, app.Router.TextInput.CursorRect.Center.X, 3 );
        }

        var review = Assert.Single( PinnedSelections, scenario => scenario.Name == "Review word extension" );
        var oracleSelection = ReviewVisualOracle( );
        var oldBuggySelection = SelectedText( review.Text, OldBuggyReviewAnchorOffset, review.Text.Length );
        Assert.Equal( review.ExpectedText, oracleSelection );
        Assert.Equal( " cd", oldBuggySelection );
        Assert.NotEqual( oldBuggySelection, oracleSelection );
    }

    [Fact]
    public void AlternateCaretWordOracleMatchesTheVisibleHebrewWord( )
    {
        const string value = "ab אבג cd";
        using var engine = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ) );
        var line = Assert.Single( engine.Layout( value, new( "Sans", FontSize ), null ).Lines );
        var clusters = VisualClusters( line );
        var left = Assert.Single( line.AlternateCarets, stop => stop.Offset == 6 );
        var anchor = new VisualStop( 6, left.X );
        var caret = VisualTarget( value, line, clusters, anchor, 1, word: true );

        // Right from the left side of gimel traverses the whole word, ending after alef.
        Assert.Equal( "אבג", VisualSelectionText( value, clusters, anchor, caret ) );
        Assert.Equal( 3, caret.Offset );
        var right = Assert.Single( line.AlternateCarets, stop => stop.Offset == 3 );
        Assert.Equal( right.X, caret.X, 3 );
    }

    private static string ReviewVisualOracle( )
    {
        const string value = "ab אבג cd";
        using var engine = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ) );
        var line = Assert.Single( engine.Layout( value, new( "Sans", FontSize ), null ).Lines );
        var clusters = VisualClusters( line );
        var latinSpace = Assert.Single( clusters, cluster => cluster.Start == 2 && cluster.End == 3 );
        var start = Assert.Single( VisualStops( line, clusters ), stop => stop.Offset == 3 &&
            MathF.Abs( stop.X - latinSpace.Right ) < TextLineGeometry.PositionTolerance );
        var anchor = start;
        var caret = start;
        var sequence = new[]
        {
            new SelectionKey( KeyCode.ArrowRight, false ),
            new SelectionKey( KeyCode.ArrowRight, false ),
            new SelectionKey( KeyCode.ArrowRight, false ),
            new SelectionKey( KeyCode.ArrowRight, true )
        };

        foreach ( var key in sequence )
        {
            var direction = Direction( key.Key );
            var isCollapsed = MathF.Abs( anchor.X - caret.X ) < TextLineGeometry.PositionTolerance;
            if ( isCollapsed )
            {
                anchor = ResolveAnchor( clusters, caret, direction );
            }

            caret = VisualTarget( value, line, clusters, caret, direction, key.Word );
        }

        return VisualSelectionText( value, clusters, anchor, caret );
    }

    private static PinnedKey Plain( KeyCode key ) => new( key, Modifiers.None );

    private static PinnedKey Shift( KeyCode key ) => new( key, Modifiers.Shift );

    private static PinnedKey WordShift( KeyCode key ) => new( key, Modifiers.Ctrl | Modifiers.Shift );

    private sealed record PinnedSelection( string Name, string Text, PinnedKey[] Strokes, string ExpectedText,
        int ExpectedOffset, bool Alternative, int? ClickedAlternateOffset = null );

    private readonly record struct PinnedKey( KeyCode Key, Modifiers Modifiers );
}
