using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class TextListTypingTests
{
    [Theory]
    [InlineData( "- ", "• " )]
    [InlineData( "* ", "• " )]
    [InlineData( "  - ", "  • " )]
    [InlineData( "[ ] ", "☐ " )]
    [InlineData( "[x] ", "☑ " )]
    [InlineData( "[X] ", "☑ " )]
    [InlineData( "  [ ] ", "  ☐ " )]
    [InlineData( "- [ ] ", "☐ " )]
    [InlineData( "• [x] ", "☑ " )]
    public void TypedMarkersConvertAndUndoRestoresTheLiteralInput( string input, string expected )
    {
        foreach ( var note in new[] { false, true } )
        {
            var s = Draft( note );
            foreach ( var character in input )
            {
                s.Send( new KeyEvent( 0, KeyCode.Space, "", true, false, Modifiers.None ) );
                s.Text( character.ToString( ) );
                s.Send( new KeyEvent( 0, KeyCode.Space, "", false, false, Modifiers.None ) );
            }

            Assert.Equal( expected, s.App.Router.TextInput!.Text );
            s.Key( TestKeys.CtrlZ );
            Assert.Equal( input, s.App.Router.TextInput!.Text );
            s.Key( TestKeys.CtrlShiftZ )
                .Key( TestKeys.Enter );

            Assert.Equal( expected, Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) ).Text );
        }
    }

    [Theory]
    [InlineData( "  • words", "  • words\n  • " )]
    [InlineData( "  9. words", "  9. words\n  10. " )]
    [InlineData( "  99. words", "  99. words\n  100. " )]
    [InlineData( "  999999999999999999999. words", "  999999999999999999999. words\n  1000000000000000000000. " )]
    [InlineData( "  ☐ words", "  ☐ words\n  ☐ " )]
    [InlineData( "  ☑ words", "  ☑ words\n  ☐ " )]
    [InlineData( "  • ", "  " )]
    [InlineData( "  10. ", "  " )]
    [InlineData( "  ☐ ", "  " )]
    [InlineData( "  ☑ ", "  " )]
    public void ShiftEnterContinuesOrEndsEachListAndUndoRestoresTheLine( string input, string expected )
    {
        var s = Draft( )
            .Text( input )
            .Key( TestKeys.ShiftEnter );

        Assert.Equal( expected, s.App.Router.TextInput!.Text );
        s.Key( TestKeys.CtrlZ );
        Assert.Equal( input, s.App.Router.TextInput!.Text );
    }

    [Theory]
    [InlineData( "☐ ", "\n☐ ", 0 )]
    [InlineData( "☐ ", "\n☐ ", 1 )]
    [InlineData( "☐ ", "\n☐ ", 2 )]
    [InlineData( "☑ ", "\n☐ ", 1 )]
    [InlineData( "☑ ", "\n☐ ", 2 )]
    [InlineData( "• ", "\n• ", 1 )]
    [InlineData( "• ", "\n• ", 2 )]
    [InlineData( "  ☐ ", "\n  ☐ ", 3 )]
    [InlineData( "  ☐ ", "\n  ☐ ", 4 )]
    [InlineData( "  • ", "\n  • ", 1 )]
    [InlineData( "  • ", "\n  • ", 4 )]
    [InlineData( "9. ", "\n10. ", 3 )]
    [InlineData( "9. ", "\n10. ", 4 )]
    [InlineData( "  99. ", "\n  100. ", 6 )]
    public void ContinuationFitsCompletelyOrRefusesWithoutTextCaretOrUndoChanges( string marker, string continuation, int spare )
    {
        foreach ( var note in new[] { false, true } )
        {
            var fitting = marker + new string( 'w', 10000 - marker.Length - continuation.Length );
            var accepted = Draft( note )
                .Text( fitting )
                .Key( TestKeys.ShiftEnter );

            Assert.Equal( fitting + continuation, accepted.App.Router.TextInput!.Text );
            accepted.Key( TestKeys.CtrlZ );
            Assert.Equal( fitting, accepted.App.Router.TextInput!.Text );

            var full = marker + new string( 'w', 10000 - marker.Length - spare );
            var refused = Draft( note )
                .Text( full );

            var caret = refused.App.Router.TextInput!.Caret;
            refused.Key( TestKeys.ShiftEnter );
            Assert.Equal( full, refused.App.Router.TextInput!.Text );
            Assert.Equal( caret, refused.App.Router.TextInput.Caret );
            Assert.Equal( "There is no room for a checkbox within the text limit", refused.App.State.Notices.Text );
            refused.Key( TestKeys.CtrlZ );
            Assert.Equal( "", refused.App.Router.TextInput!.Text );
        }
    }

    [Theory]
    [InlineData( "middle" )]
    [InlineData( "selection" )]
    [InlineData( "preedit" )]
    [InlineData( "paste" )]
    [InlineData( "tab" )]
    [InlineData( "number" )]
    public void ConversionOnlyRunsForEligibleTyping( string situation )
    {
        // The positive control makes this fail if conversion is missing altogether.
        var s = Draft( )
            .Text( "-" )
            .Text( " " );

        Assert.Equal( "• ", s.App.Router.TextInput!.Text );
        s.Key( TestKeys.CtrlA )
            .Key( TestKeys.Backspace );

        var expected = "- ";
        switch ( situation )
        {
            case "middle":
                s.Text( "word " )
                    .Text( "-" )
                    .Text( " " );

                expected = "word - ";
                break;
            case "selection":
                s.Text( "-x" )
                    .Key( TestKeys.ShiftArrowLeft )
                    .Text( " " );

                break;
            case "preedit":
                s.Text( "-" )
                    .Send( new TextPreedit( 0, " ", 0, 1 ) );

                Assert.Equal( "-", s.App.Router.TextInput!.Text );
                s.Text( " " );
                break;
            case "paste":
                s.Key( TestKeys.CtrlV );
                var read = Assert.Single( s.Effects.OfType<ReadTextClipboard>( ) );
                s.Complete( read, new TextPaste( read.Generation, read.Revision, "- " ) );
                break;
            case "tab":
                s.Text( "\t-" )
                    .Text( " " );

                expected = "\t- ";
                break;
            case "number":
                s.Text( "123." )
                    .Text( " " );

                expected = "123. ";
                break;
        }

        Assert.Equal( expected, s.App.Router.TextInput!.Text );
    }

    [Fact]
    public void AMarkerTypedBeforeAnIndentedBulletAfterTheCaretWasSelectedConvertsAsTyped( )
    {
        var s = Draft( )
            .Text( " " )
            .Text( " " )
            .Text( "-" )
            .Text( " " );

        Assert.Equal( "  • ", s.App.Router.TextInput!.Text );
        s.Send( new TextSelectionChanged( 0, 0, 0 ) )
            .Text( "-" )
            .Text( " " );

        Assert.Equal( "•   • ", s.App.Router.TextInput!.Text );
        s.Key( TestKeys.CtrlZ );
        Assert.Equal( "-   • ", s.App.Router.TextInput!.Text );
    }

    [Fact]
    public void UndoAfterTheCaretWasSelectedRestoresTheMarkerTypedThere( )
    {
        var s = Draft( )
            .Text( "*" )
            .Text( " " );

        Assert.Equal( "• ", s.App.Router.TextInput!.Text );
        s.Send( new TextSelectionChanged( 0, 0, 0 ) )
            .Text( "-" )
            .Text( " " );

        Assert.Equal( "• • ", s.App.Router.TextInput!.Text );
        s.Key( TestKeys.CtrlZ );
        Assert.Equal( "- • ", s.App.Router.TextInput!.Text );
    }

    [Fact]
    public void ASpaceRefusedAtTheCharacterLimitLeavesTheMarkerBeforeItAsTyped( )
    {
        var full = new string( 'w', TextLimits.MaximumCharacters - 3 ) + "\n- ";
        var s = Draft( )
            .Key( TestKeys.CtrlV );

        var read = Assert.Single( s.Effects.OfType<ReadTextClipboard>( ) );
        s.Complete( read, new TextPaste( read.Generation, read.Revision, full ) );

        Assert.Equal( full, s.App.Router.TextInput!.Text );
        s.Text( " " );
        Assert.Equal( full, s.App.Router.TextInput!.Text );
    }

    [Fact]
    public void FindStillMatchesWordsAfterListEditing( )
    {
        var s = Draft( )
            .Text( "-" )
            .Text( " " )
            .Text( "needle" )
            .Key( TestKeys.ShiftEnter )
            .Text( "other" );

        Assert.Equal( "• needle\n• other", s.App.Router.TextInput!.Text );
        s.Key( TestKeys.Enter )
            .Command( CommandNames.FindText )
            .Text( "needle" );

        Assert.Single( s.App.Build( ), node => node.Payload is FindHighlightVisual );
        Assert.Equal( "• needle\n• other", Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) ).Text );
    }

    private static Scenario Draft( bool note = false ) => Scenario.Start( )
        .Command( note ? CommandNames.EnterStickyNoteMode : CommandNames.EnterTextMode )
        .Press( 200, 200 )
        .Release( );
}
