using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class FullTextEditorTests
{
    [Theory]
    [InlineData( "Ctrl+A" )]
    [InlineData( "ArrowLeft" )]
    [InlineData( "Shift+ArrowLeft" )]
    public void LatePasteLeavesTheNewTargetAlone( string key )
    {
        const string Original = "Keep this paragraph";
        var s = Draft( )
            .Text( Original )
            .Key( TestKeys.CtrlV );

        var read = Assert.Single( s.Effects.OfType<ReadTextClipboard>( ) );
        s.Key( key );
        var target = s.App.Router.TextInput;

        s.Complete( read, new TextPaste( read.Generation, read.Revision, "Late" ) );

        Assert.Equal( target, s.App.Router.TextInput );
        Assert.False( s.App.State.Operations.IsBusy( OperationSlot.TextPaste ) );

        s.Key( TestKeys.Enter );

        Assert.Equal( Original, Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) ).Text );
    }

    [Fact]
    public void LatePasteDoesNotEndComposition( )
    {
        var s = Draft( )
            .Text( "before" )
            .Key( TestKeys.CtrlV );

        var read = Assert.Single( s.Effects.OfType<ReadTextClipboard>( ) );
        s.Send( new TextPreedit( 0, "pending", 0, 7 ) );

        s.Complete( read, new TextPaste( read.Generation, read.Revision, "Late" ) );

        Assert.Equal( "before", s.App.Router.TextInput!.Text );
        Assert.Contains( s.App.Build( ), node => node.Payload is TextSelectionVisual { Underline: true } );
    }

    [Fact]
    public void RefusedPasteAndRepeatedSelectionLeaveTheAdmittedTargetIntact( )
    {
        var s = Draft( )
            .Text( "abc שלום" )
            .Key( TestKeys.CtrlA )
            .Key( TestKeys.CtrlV )
            .Key( TestKeys.ArrowLeft )
            .Key( TestKeys.CtrlV )
            .Key( TestKeys.CtrlA )
            .Key( TestKeys.CtrlA );

        var read = Assert.Single( s.Effects.OfType<ReadTextClipboard>( ) );

        s.Complete( read, new TextPaste( read.Generation, read.Revision, "new" ) );

        Assert.Equal( "new", s.App.Router.TextInput!.Text );

        s.Key( TestKeys.CtrlZ );

        Assert.Equal( "abc שלום", s.App.Router.TextInput!.Text );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ExhaustingTrimmedHistoryKeepsTheDraftAndRedo( bool existing )
    {
        var s = Draft( );
        if ( existing )
        {
            s.Text( "original" )
                .Key( TestKeys.Enter )
                .Command( CommandNames.EnterSelectMode )
                .Command( CommandNames.SelectAllObjects )
                .Key( TestKeys.Enter )
                .Key( TestKeys.CtrlA );
        }

        var history = s.UndoCount;
        var text = new string( 'w', 210 );
        s.Text( text );

        for ( var i = 0; i < 200; i++ )
        {
            s.Key( TestKeys.Backspace );
        }

        for ( var i = 0; i < 200; i++ )
        {
            s.Key( TestKeys.CtrlZ );
        }

        Assert.Equal( text, s.App.Router.TextInput!.Text );
        s.Key( TestKeys.CtrlA )
            .Send( new TextPreedit( 0, "pending", 0, 7, ReplaceSelection: false ) );

        var boundary = s.App.Router.TextInput;

        s.Key( TestKeys.CtrlZ )
            .Key( TestKeys.CtrlZ );

        Assert.Equal( boundary, s.App.Router.TextInput );
        Assert.Equal( history, s.UndoCount );
        Assert.Contains( s.App.Build( ), node => node.Payload is TextSelectionVisual { Underline: true } );

        s.Key( TestKeys.CtrlShiftZ );

        Assert.Equal( text[..^1], s.App.Router.TextInput!.Text );
    }

    [Fact]
    public void RepeatedPointerMotionAtTheSameTargetStillAllowsPaste( )
    {
        var s = Draft( )
            .Text( "abcd" )
            .Press( 210, 185 )
            .Move( 230, 185 )
            .Key( TestKeys.CtrlV );

        var read = Assert.Single( s.Effects.OfType<ReadTextClipboard>( ) );

        s.Move( 230, 185 )
            .Release( )
            .Complete( read, new TextPaste( read.Generation, read.Revision, "X" ) );

        Assert.Equal( "aXd", s.App.Router.TextInput!.Text );
    }

    [Fact]
    public void FullHistoryKeepsGroupedCommitsAndRestoresTheSelectionBeforeBranching( )
    {
        var editor = new TextEditorBuffer( "before" );
        for ( var step = 0; step < 200; step++ )
        {
            editor.Replace( "x", typing: true );
        }

        editor.Replace( "y", typing: true, join: true );
        editor.Replace( "" );
        editor.ApplyCommit( new TextCommit( 0, "y", 1, 0 ), join: false );

        Assert.False( editor.HistoryTrimmed );

        editor.Select( 1, 4 );
        editor.ApplyCommit( new TextCommit( 0, "test", 1, 1 ), join: false );

        Assert.True( editor.HistoryTrimmed );
        Assert.True( editor.Undo( ) );
        Assert.Equal( "efo", editor.Selection );
        Assert.Equal( 207, editor.Text.Length );

        editor.ReplaceRange( 0, 6, "• ", literalPrefix: "- " );

        Assert.False( editor.Undo( redo: true ) );
        Assert.True( editor.Undo( ) );
        Assert.StartsWith( "- ", editor.Text, StringComparison.Ordinal );

        for ( var step = 1; step < 200; step++ )
        {
            Assert.True( editor.Undo( ) );
        }

        Assert.False( editor.Undo( ) );
        Assert.True( editor.HistoryTrimmed );

        for ( var step = 0; step < 200; step++ )
        {
            Assert.True( editor.Undo( redo: true ) );
        }

        Assert.False( editor.Undo( redo: true ) );
        Assert.StartsWith( "• ", editor.Text, StringComparison.Ordinal );
    }

    [Fact]
    public void UnchangedCompositionPreservesRedoAfterWordDeletion( )
    {
        var editor = new TextEditorBuffer( "one two" );
        for ( var step = 0; step < 200; step++ )
        {
            editor.Replace( "x" );
        }

        editor.Delete( backwards: true, word: true );

        Assert.Equal( "one ", editor.Text );
        Assert.True( editor.HistoryTrimmed );
        Assert.True( editor.Undo( ) );

        editor.ApplyCommit( new TextCommit( 0, "x", 1, 0 ), join: false );

        Assert.True( editor.Undo( redo: true ) );
        Assert.Equal( "one ", editor.Text );
    }

    [Fact]
    public void UntrimmedUndoStillDiscardsAnEmptyDraft( )
    {
        var s = Draft( )
            .Text( "a" )
            .Key( TestKeys.CtrlZ )
            .Key( TestKeys.CtrlZ );

        Assert.DoesNotContain( TestSurfaceNames.Text, s.Surfaces );
    }

    [Theory]
    [InlineData( "one   two", 4, "   " )]
    [InlineData( "one!!", 5, "!!" )]
    [InlineData( "a漢字", 2, "字" )]
    [InlineData( "é two", 0, "é" )]
    [InlineData( "abc שלום", 6, "שלום" )]
    [InlineData( "", 0, "" )]
    public void WordSelectionIncludesTheRunUnderThePointer( string text, int offset, string expected )
    {
        var editor = new TextEditorBuffer( text );

        editor.SelectWord( offset );

        Assert.Equal( expected, editor.Selection );
    }
}
