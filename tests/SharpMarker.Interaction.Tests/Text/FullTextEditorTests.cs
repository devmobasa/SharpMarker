using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class FullTextEditorTests
{
    [Theory]
    [InlineData( "e\u0301" )]
    [InlineData( "👩‍👩‍👧‍👦" )]
    [InlineData( "🇩🇪" )]
    public void MovingAndDeletingNeverSplitAnExtendedGrapheme( string cluster )
    {
        var s = Draft( )
            .Text( "a" + cluster + "b" )
            .Key( TestKeys.ArrowLeft )
            .Key( TestKeys.ArrowLeft )
            .Key( TestKeys.Delete )
            .Key( TestKeys.Enter );

        Assert.Equal( "ab", Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) )
            .Text );
    }

    [Fact]
    public void WordDocumentAndSelectionMovesReplaceTheSelectedRange( )
    {
        var s = Draft( )
            .Text( "first second" )
            .Key( "Ctrl+ArrowLeft" )
            .Send( new KeyEvent( 0, KeyCode.Home, "", true, false, Modifiers.Ctrl | Modifiers.Shift ) )
            .Text( "new " )
            .Key( TestKeys.Enter );

        Assert.Equal( "new second", Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) )
            .Text );
    }

    [Fact]
    public void ShiftSelectionCollapsesToItsEdgeWithoutAnExtraMove( )
    {
        var s = Draft( )
            .Text( "abcd" )
            .Key( TestKeys.ShiftArrowLeft )
            .Key( TestKeys.ShiftArrowLeft )
            .Key( TestKeys.ArrowLeft )
            .Text( "X" )
            .Key( TestKeys.Enter );

        Assert.Equal( "abXcd", Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) )
            .Text );
    }

    [Fact]
    public void VerticalMovesKeepThePreferredColumnAndHomeUsesTheVisualLine( )
    {
        var s = Draft( )
            .Text( "abcdef\nx\nabcdef" )
            .Send( new KeyEvent( 0, KeyCode.Home, "", true, false, Modifiers.Ctrl ) )
            .Key( TestKeys.ArrowRight )
            .Key( TestKeys.ArrowRight )
            .Key( TestKeys.ArrowRight )
            .Key( TestKeys.ArrowDown )
            .Key( TestKeys.ArrowDown )
            .Text( "X" )
            .Key( TestKeys.Home )
            .Text( "Y" )
            .Key( TestKeys.Enter );

        Assert.Equal( "abcdef\nx\nYabcXdef", Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) )
            .Text );
    }

    [Fact]
    public void EditorUndoCoalescesTypingAndRedoRestoresTheDraftWithoutDocumentHistory( )
    {
        var s = Draft( )
            .Text( "a" )
            .Text( "b" )
            .Text( "c" )
            .Key( TestKeys.CtrlZ );

        Assert.Contains( TestSurfaceNames.Text, s.Surfaces );
        Assert.Equal( "", s.App.Router.TextInput!.Text );
        Assert.Equal( 0, s.UndoCount );
        s
            .Key( TestKeys.CtrlShiftZ )
            .Key( TestKeys.Enter );

        Assert.Equal( "abc", Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) )
            .Text );

        Assert.Equal( 1, s.UndoCount );
    }

    [Fact]
    public void ExistingEmptyTextDeletesInOneUndoStepAndUndoRestoresIt( )
    {
        var s = Draft( )
            .Text( "original" )
            .Key( TestKeys.Enter )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        var original = Assert.Single( s.Scene.Shapes );
        s
            .Key( TestKeys.Enter )
            .Key( TestKeys.CtrlA )
            .Key( TestKeys.Backspace )
            .Key( TestKeys.Enter );

        Assert.Empty( s.Scene.Shapes );
        s.Command( CommandNames.Undo );
        Assert.Equal( original, Assert.Single( s.Scene.Shapes ) );
    }

    [Fact]
    public void EditorCopyWithoutSelectionDoesNothingAndKeepsTheDraft( )
    {
        var s = Draft( )
            .Text( "copy me" )
            .Key( TestKeys.CtrlA )
            .Key( TestKeys.CtrlC );

        var copied = Assert.Single( s.Effects.OfType<TextClipboardWrite>( ) );
        Assert.Equal( "copy me", copied.Text );
        Assert.Equal( "text/plain;charset=utf-8", copied.Mime );
        Assert.DoesNotContain( s.Effects, effect => effect is CaptureScreen );
        s
            .Key( TestKeys.ArrowRight )
            .Key( TestKeys.CtrlC );

        Assert.DoesNotContain( s.Effects, effect => effect is CaptureScreen or Exit );
        Assert.Single( s.Effects.OfType<TextClipboardWrite>( ) );
        Assert.Contains( TestSurfaceNames.Text, s.Surfaces );
        Assert.Equal( "copy me", s.App.Router.TextInput!.Text );
    }

    [Fact]
    public void CutKeepsTheTextUntilClipboardPublicationSucceeds( )
    {
        var s = Draft( )
            .Text( "cut me" )
            .Key( TestKeys.CtrlA )
            .Key( TestKeys.CtrlX );

        Assert.Equal( "cut me", s.App.Router.TextInput!.Text );
        var copied = Assert.Single( s.Effects.OfType<TextClipboardWrite>( ) );
        s.Complete( copied, new OperationFailure( "Clipboard unavailable" ) );
        Assert.Equal( "cut me", s.App.Router.TextInput!.Text );
    }

    [Fact]
    public void StaleTextPasteCannotOverwriteNewTyping( )
    {
        var s = Draft( )
            .Text( "before" )
            .Key( TestKeys.CtrlV );

        var read = Assert.Single( s.Effects.OfType<ReadTextClipboard>( ) );
        s
            .Text( " after" )
            .Complete( read, new TextPaste( read.Generation, read.Revision, "STALE" ) )
            .Key( TestKeys.Enter );

        Assert.Equal( "before after", Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) )
            .Text );
    }

    [Fact]
    public void AnImeDeleteAndCommitIsOneEditorUndoStep( )
    {
        var s = Draft( )
            .Text( "aक्" )
            .Advance( 1100 )
            .Text( "Z", deleteBefore: 1 )
            .Key( TestKeys.CtrlZ );

        Assert.Equal( "aक्", s.App.Router.TextInput!.Text );
    }

    [Fact]
    public void ANewEditorCanPasteAfterThePreviousDraftClosesBeforeItsPasteCompletes( )
    {
        var s = Draft( )
            .Text( "first" )
            .Key( TestKeys.CtrlV );

        var old = Assert.Single( s.Effects.OfType<ReadTextClipboard>( ) );
        s
            .Key( TestKeys.Enter )
            .Command( CommandNames.EnterTextMode )
            .Press( 400, 300 )
            .Release( )
            .Text( "second" )
            .Key( TestKeys.CtrlV );

        var requests = s
            .Effects.OfType<ReadTextClipboard>( )
            .ToArray( );

        Assert.Equal( 2, requests.Length );
        Assert.Contains( s.Effects, effect => effect is CancelOperation cancel && cancel.Operation == old.Operation );
        s.Complete( old, new TextPaste( old.Generation, old.Revision, "STALE" ) );
        Assert.Equal( "second", s.App.Router.TextInput!.Text );
        s.Complete( requests[1], new TextPaste( requests[1].Generation, requests[1].Revision, " pasted" ) );
        Assert.Equal( "second pasted", s.App.Router.TextInput!.Text );
    }

    [Fact]
    public void ADoubleClickOnLockedTextOpensPropertiesWithoutAnEditor( )
    {
        var s = Draft( )
            .Text( "locked" )
            .Key( TestKeys.Enter )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.LockSelection )
            .Press( 220, 185 )
            .Release( )
            .Press( 220, 185 )
            .Release( );

        Assert.Contains( TestSurfaceNames.Properties, s.Surfaces );
        Assert.DoesNotContain( TestSurfaceNames.Text, s.Surfaces );
    }

    [Fact]
    public void SuccessfulCutRemovesTheSelectedRangeAsOneEditorUndoStep( )
    {
        var s = Draft( )
            .Text( "cut me" )
            .Key( TestKeys.CtrlA )
            .Key( TestKeys.CtrlX );

        var copy = Assert.Single( s.Effects.OfType<TextClipboardWrite>( ) );
        s.Complete( copy, copy.Completion );
        Assert.Equal( "", s.App.Router.TextInput!.Text );
        s.Key( TestKeys.CtrlZ );
        Assert.Equal( "cut me", s.App.Router.TextInput!.Text );
    }

    [Fact]
    public void PreeditIsPaintedButNeverEntersTheCommittedText( )
    {
        var s = Draft( )
            .Text( "saved" )
            .Send( new TextPreedit( 0, "pending", 0, 7 ) );

        Assert.Equal( "saved", s.App.Router.TextInput!.Text );
        Assert.Contains( s.App.Build( ), node => node.Payload is TextSelectionVisual { Underline: true } );
        s.Key( TestKeys.Enter );
        Assert.Equal( "saved", Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) )
            .Text );
    }

    [Theory]
    [InlineData( "one two", "Ctrl+ArrowLeft", "one Xtwo" )]
    [InlineData( "漢かな", "Ctrl+ArrowLeft", "漢かXな" )]
    [InlineData( "𠀀𠀁", "Ctrl+ArrowLeft", "𠀀X𠀁" )]
    [InlineData( "one two", "Ctrl+Backspace", "one X" )]
    [InlineData( "word_12!", "Ctrl+Backspace", "word_12X" )]
    [InlineData( "two   ", "Ctrl+Backspace", "X" )]
    [InlineData( "one two", "Ctrl+Shift+ArrowLeft", "one X" )]
    [InlineData( "é 👩‍👩‍👧‍👦", "Ctrl+ArrowLeft", "é X👩‍👩‍👧‍👦" )]
    [InlineData( "word é", "Ctrl+Backspace", "word X" )]
    [InlineData( "abc שלום", "Ctrl+Backspace", "abc X" )]
    public void WordOperationsUseIndependentExpectedBoundaries( string input, string key, string expected )
    {
        var s = Draft( )
            .Text( input )
            .Key( key )
            .Text( "X" )
            .Key( TestKeys.Enter );

        Assert.Equal( expected, Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) )
            .Text );
    }

    [Fact]
    public void EmptyPreeditEventPreservesTheSelectionBeforeClearingComposition( )
    {
        var s = Draft( )
            .Text( "selected" )
            .Key( TestKeys.CtrlA )
            .Send( new TextPreedit( 0, "", 0, 0 ) );

        Assert.Equal( "selected", s.App.Router.TextInput!.Text );
        Assert.Equal( 8, s.App.Router.TextInput.Caret );
        Assert.Equal( 0, s.App.Router.TextInput.Anchor );
    }

    [Fact]
    public void PasteNormalizesLineEndingsAndControlsAndKeepsTheFittingGraphemePrefix( )
    {
        var s = Draft( )
            .Text( new string( 'a', 9993 ) )
            .Key( TestKeys.CtrlV );

        var read = Assert.Single( s.Effects.OfType<ReadTextClipboard>( ) );
        s
            .Complete( read, new TextPaste( read.Generation, read.Revision, "\r\n\u0001b\tc👩‍👧" ) )
            .Key( TestKeys.Enter );

        Assert.Equal( new string( 'a', 9993 ) + "\nb\tc", Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) )
            .Text );
    }

    [Fact]
    public void EditorHistoryEmptyUndoDiscardsOnlyTheNewDraft( )
    {
        var s = Draft( )
            .Key( TestKeys.CtrlZ );

        Assert.DoesNotContain( TestSurfaceNames.Text, s.Surfaces );
        Assert.Empty( s.Scene.Shapes );
        Assert.Equal( 0, s.UndoCount );
    }

    [Theory]
    [InlineData( "one two", "one X" )]
    [InlineData( "one     two", "oneXtwo" )]
    [InlineData( "one !!!!", "one X" )]
    public void DoubleClickSelectsAWordAndTripleClickSelectsItsParagraph( string text, string expected )
    {
        var word = Draft( )
            .Text( text )
            .Press( 260, 185 )
            .Release( )
            .Press( 260, 185 )
            .Release( )
            .Text( "X" )
            .Key( TestKeys.Enter );

        Assert.Equal( expected, Assert.IsType<TextShape>( Assert.Single( word.Scene.Shapes ) )
            .Text );

        var paragraph = Draft( )
            .Text( $"{text}\nother" )
            .Press( 260, 185 )
            .Release( )
            .Press( 260, 185 )
            .Release( )
            .Press( 260, 185 )
            .Release( )
            .Text( "X" )
            .Key( TestKeys.Enter );

        Assert.Equal( "X\nother", Assert.IsType<TextShape>( Assert.Single( paragraph.Scene.Shapes ) )
            .Text );
    }

    [Fact]
    public void ADragSelectsTextAndAltDragMovesItsBlockWithoutChangingTheBuffer( )
    {
        var s = Draft( )
            .Text( "abcd" )
            .Press( 210, 185 )
            .Move( 230, 185 )
            .Release( )
            .Text( "X" );

        Assert.Equal( "aXd", s.App.Router.TextInput!.Text );
        s
            .Press( 215, 185, Modifiers.Alt )
            .Move( 255, 215, Modifiers.Alt )
            .Release( Modifiers.Alt )
            .Key( TestKeys.Enter );

        var shape = Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( "aXd", shape.Text );
        Assert.Equal( new Point2( 240, 210 ), shape.Placement.Origin );
    }

    [Theory]
    [InlineData( 0, 400 )]
    [InlineData( 6, 0 )]
    public void APressAtTheClickWindowOrRadiusIsTheNextClickAsOnAnObject( int pixels, int milliseconds )
    {
        var word = Draft( )
            .Text( "one two" )
            .Press( 260, 185 )
            .Release( )
            .Advance( milliseconds )
            .Press( 260 + pixels, 185 )
            .Release( )
            .Text( "X" )
            .Key( TestKeys.Enter );

        Assert.Equal( "one X", Assert.IsType<TextShape>( Assert.Single( word.Scene.Shapes ) )
            .Text );
    }

    private static Scenario Draft( ) => Scenario
        .Start( )
        .Command( CommandNames.EnterTextMode )
        .Press( 200, 200 )
        .Release( );
}
