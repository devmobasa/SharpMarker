using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.TestSupport;

namespace SharpMarker.Rendering.Tests;

public sealed partial class BidirectionalSelectionSequenceTests
{
    private const float TextOriginX = 200;

    private const float TextOriginY = 150;

    private const float FontSize = 24;

    private const float ClickPositionFraction = .25f;

    private const float ClickSeparationMilliseconds = 1000;

    private const int MaximumSequenceLength = 4;

    private const int WhitespaceWordCategory = 0;

    private const int TextWordCategory = 1;

    private const int PunctuationWordCategory = 2;

    private const string TwoRtlRunsText = "ab אבג x דה cd";

    private static readonly SelectionKey[] AvailableKeys =
    [
        new( KeyCode.ArrowLeft, false ),
        new( KeyCode.ArrowRight, false ),
        new( KeyCode.ArrowLeft, true ),
        new( KeyCode.ArrowRight, true )
    ];

    [Fact]
    public void EveryShortMixedDirectionSelectionSequenceMatchesTheVisualClusterOracle( )
    {
        foreach ( var value in new[] { "ab אבג cd", TwoRtlRunsText } )
        {
            using var engine = new SkiaTextLayoutEngine( BidirectionalFonts.Hebrew( ) );
            var layout = engine.Layout( value, new( "Sans", FontSize ), null );
            var line = Assert.Single( layout.Lines );
            var clusters = VisualClusters( line );
            if ( value == TwoRtlRunsText )
            {
                Assert.Equal( 2, VisualRightToLeftRunCount( clusters ) );
            }

            var positions = VisualStops( line, clusters );
            var sequences = SelectionSequences( );

            foreach ( var start in positions )
            {
                var app = Editor( engine, value );
                var timestamp = 0L;

                foreach ( var sequence in sequences )
                {
                    PlaceCaret( app, start, line, ref timestamp );
                    Assert.Equal( start.Offset, app.Router.TextInput!.Caret );
                    Assert.Equal( TextOriginX + start.X, app.Router.TextInput.CursorRect.Center.X, 3 );
                    var caret = start;
                    var anchor = start;
                    foreach ( var key in sequence )
                    {
                        var direction = Direction( key.Key );
                        var selectionIsCollapsed = MathF.Abs( anchor.X - caret.X ) < TextLineGeometry.PositionTolerance;
                        if ( selectionIsCollapsed )
                        {
                            anchor = ResolveAnchor( clusters, caret, direction );
                        }

                        caret = VisualTarget( value, line, clusters, caret, direction, key.Word );
                        var modifiers = SelectionModifiers( key.Word );
                        Key( app, key.Key, modifiers );
                        var selected = app.Router.TextInput!;
                        var expectedText = VisualSelectionText( value, clusters, anchor, caret );
                        var actualText = RenderedSelectionText( app, value, clusters );
                        var context = $"text={value}, start=({start.Offset},{start.X}), sequence={Format( sequence )}, key={key}, " +
                            $"expectedStop=({caret.Offset},{caret.X}), actualStops=({selected.Anchor},{selected.Caret}), " +
                            $"actualX={selected.CursorRect.Center.X - TextOriginX}";

                        Assert.True( expectedText == actualText, $"{context}, expected text='{expectedText}', actual text='{actualText}'" );
                        Assert.Equal( caret.Offset, selected.Caret );
                        Assert.Equal( TextOriginX + caret.X, selected.CursorRect.Center.X, 3 );
                    }
                }
            }
        }
    }

}
