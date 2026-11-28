using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class CanvasTextPasteTests
{
    [Theory]
    [InlineData( "en", "Pasted 1 object" )]
    [InlineData( "zh-CN", "已粘贴 1 个对象" )]
    public void PlainTextUsesCurrentStyleAtThePointerAndIsOneSelectedUndoStep( string language, string notice )
    {
        var s = Start( language )
            .Command( CommandNames.ToggleTextBold )
            .Command( CommandNames.ToggleTextItalic );
        s
            .Move( 200, 200 )
            .Key( TestKeys.CtrlV );
        var read = Assert.Single( s.Effects.OfType<ReadPaste>( ) );
        s.Complete( read, new PastedCanvasText( s.Scene.Id, "# Title\r\n- literal **text**\r\n" ) );
        var shape = Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( "# Title\n- literal **text**", shape.Text );
        Assert.Equal( s.Session.Tools.Text, shape.TextStyle );
        Assert.Equal( s.Session.Tools.StyleFor( Tool.Text ), shape.Style );
        Assert.InRange( shape.WrapWidth!.Value, 1, 640 );
        var bounds = s.App.State.Kinds.WorldBounds( shape, s.App.State.ShapeContext );
        Assert.Equal( new Point2( 200, 200 ), new Point2( bounds.Left, bounds.Top ) );
        Assert.Equal( [shape.Id], s.App.State.Selection );
        Assert.Equal( notice, s.App.State.Notices.Text );
        Assert.Equal( 1, s.UndoCount );
        s.Command( CommandNames.Undo );
        Assert.Empty( s.Scene.Shapes );
        s.Command( CommandNames.Redo );
        Assert.Equal( shape, Assert.Single( s.Scene.Shapes ) );
    }

    [Fact]
    public void PointerOutsideTheCanvasUsesTheViewCentre( )
    {
        var s = Start( );
        s
            .Move( -10, -10 )
            .Command( CommandNames.PasteShapes );
        var read = Assert.Single( s.Effects.OfType<ReadPaste>( ) );
        s.Complete( read, new PastedCanvasText( s.Scene.Id, "centre" ) );
        var shape = Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) );
        var bounds = s.App.State.Kinds.WorldBounds( shape, s.App.State.ShapeContext );
        Assert.Equal( new Point2( 500, 400 ), new Point2( bounds.Left, bounds.Top ) );
        Assert.Equal( 640, shape.WrapWidth );
    }

    [Fact]
    public void NotesStripMarkersUseTheChosenColourAndFormANonOverlappingGridInOneUndoStep( )
    {
        var s = Start( );
        s
            .Command( CommandNames.NoteColorBlue )
            .Move( 80, 80 )
            .Command( CommandNames.PasteAsNotes );
        var read = Assert.Single( s.Effects.OfType<ReadPaste>( ) );
        Assert.True( read.AsNotes );
        s.Complete( read, new PastedCanvasText( s.Scene.Id, "- First\n* Second\n+ Third\n1. Fourth\n[ ] Fifth\n[x] Sixth\n- [x] Seventh\n\n- \n", true ) );
        var notes = s
            .Scene.Shapes.Cast<TextShape>( )
            .ToArray( );
        Assert.Equal( ["First", "Second", "Third", "Fourth", "☐ Fifth", "☑ Sixth", "☑ Seventh"], notes.Select( note => note.Text ) );
        Assert.All( notes, note =>
        {
            Assert.True( StickyNotes.IsNote( note ) );
            Assert.Equal( new Rgba( 196, 226, 255 ), note.TextStyle.Background );
            Assert.Equal( StickyNotes.Ink, note.Style.Stroke );
        } );

        var frames = notes
            .Select( note => s.App.State.Kinds.WorldBounds( note, s.App.State.ShapeContext ) )
            .ToArray( );
        Assert.Equal( new Point2( 80, 80 ), new Point2( frames[0].Left, frames[0].Top ) );
        Assert.Equal( frames[0].Top, frames[2].Top );
        Assert.Equal( frames[0].Left, frames[3].Left );
        Assert.True( frames[1].Left >= frames[0].Right + 16 );
        Assert.Equal( frames[1].Left - frames[0].Left, frames[2].Left - frames[1].Left );
        Assert.Equal( 16, frames[3].Top - frames[0].Bottom, 3 );
        Assert.Equal( notes.Select( note => note.Id ), s.App.State.Selection );
        Assert.Equal( 1, s.UndoCount );
        s.Command( CommandNames.Undo );
        Assert.Empty( s.Scene.Shapes );
    }

    [Theory]
    [InlineData( "- [ ] task", "☐ task" )]
    [InlineData( "123. [X] task", "☑ task" )]
    [InlineData( "[ ]", "☐ " )]
    [InlineData( "[x]", "☑ " )]
    [InlineData( "[ ] task", "☐ task" )]
    [InlineData( "[x] task", "☑ task" )]
    [InlineData( "- [x] task", "☑ task" )]
    [InlineData( "[x]task", "[x]task" )]
    [InlineData( "-word", "-word" )]
    [InlineData( "1.2 decimal", "1.2 decimal" )]
    [InlineData( "# heading **bold**", "# heading **bold**" )]
    public void OnlyLeadingListMarkersAreRemovedAndCheckboxStateIsPreserved( string input, string expected )
    {
        var s = Paste( input, true );
        Assert.Equal( expected, Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) ).Text );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void CharacterLimitIsAcceptedExactlyAndRefusesTheWholePasteBeyondIt( bool notes )
    {
        Assert.Equal( 10000, Assert.IsType<TextShape>( Assert.Single( Paste( new string( 'a', 10000 ), notes ).Scene.Shapes ) ).Text.Length );
        var oversized = notes ? "good\n" + new string( 'a', 10001 ) : new string( 'a', 10001 );
        var refused = Paste( oversized, notes );
        Assert.Empty( refused.Scene.Shapes );
        Assert.Equal( 0, refused.UndoCount );
        Assert.Equal( "Text exceeds the limit of 10000 characters per box; nothing was pasted", refused.App.State.Notices.Text );
    }

    [Fact]
    public void NoteLimitIsFiftyAndRefusalDoesNotPartiallyPasteOrLoseTheSelection( )
    {
        var full = Paste( string.Join( '\n', Enumerable.Repeat( "Note", 50 ) ), true );
        Assert.Equal( 50, full.Scene.Shapes.Length );
        var first = full.App.State.Kinds.WorldBounds( full.Scene.Shapes[0], full.App.State.ShapeContext );
        Assert.Equal( 80, first.Top );
        var s = Paste( "existing", false );
        var selection = s.App.State.Selection;
        s.Command( CommandNames.PasteAsNotes );
        var read = s.Effects.OfType<ReadPaste>( ).Last( );
        s.Complete( read, new PastedCanvasText( s.Scene.Id, string.Join( '\n', Enumerable.Repeat( "Note", 51 ) ), true ) );
        Assert.Single( s.Scene.Shapes );
        Assert.Equal( selection, s.App.State.Selection );
        Assert.Equal( 1, s.UndoCount );
        Assert.Equal( "Paste as notes accepts at most 50 notes; nothing was pasted", s.App.State.Notices.Text );
    }

    [Theory]
    [InlineData( "", false, "The clipboard has no non-empty text to paste" )]
    [InlineData( "\u0001\0", false, "The clipboard has no non-empty text to paste" )]
    [InlineData( "- \n* ", true, "The clipboard has no non-empty text to paste" )]
    [InlineData( null, false, "The clipboard text cannot be pasted" )]
    public void EmptyOrUnusableTextDoesNotChangeTheDocument( string? text, bool notes, string notice )
    {
        var s = Paste( text, notes );
        Assert.Empty( s.Scene.Shapes );
        Assert.Equal( 0, s.UndoCount );
        Assert.Equal( notice, s.App.State.Notices.Text );
    }

    [Fact]
    public void CanvasPasteCannotAcceptTextFromAnotherPage( )
    {
        var s = Start( )
            .Command( CommandNames.PasteShapes );
        var read = Assert.Single( s.Effects.OfType<ReadPaste>( ) );
        var old = s.Scene.Id;
        s
            .Command( CommandNames.NewScene )
            .Complete( read, new PastedCanvasText( old, "late" ) );
        Assert.Empty( s.Scene.Shapes );
        Assert.Equal( 0, s.UndoCount );
    }

    [Fact]
    public void ControlVWhileEditingStillReplacesTheTextSelectionInsideItsBox( )
    {
        var s = Start( )
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 200 )
            .Release( )
            .Text( "old" )
            .Key( TestKeys.CtrlA )
            .Key( TestKeys.CtrlV );
        Assert.Empty( s.Effects.OfType<ReadPaste>( ) );
        var read = Assert.Single( s.Effects.OfType<ReadTextClipboard>( ) );
        s
            .Complete( read, new TextPaste( read.Generation, read.Revision, "new\ntext" ) )
            .Key( TestKeys.Enter );
        Assert.Equal( "new\ntext", Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) ).Text );
    }

    [Fact]
    public void NotesCannotStartWhileACanvasStrokeIsInProgress( )
    {
        var s = Start( )
            .Press( 200, 200 )
            .Move( 220, 220 )
            .Command( CommandNames.PasteAsNotes );

        Assert.Empty( s.Effects.OfType<ReadPaste>( ) );
        Assert.Contains( "Finish", s.App.State.Notices.Text );
    }

    private static Scenario Start( string language = "en" )
    {
        var config = new AppConfig { Ui = new( ) { Language = language } };
        var ui = language == "zh-CN" ? UiText.SimplifiedChinese : UiText.English;

        return Scenario.Start( config, size: new( 1000, 800 ), uiText: ui );
    }

    private static Scenario Paste( string? text, bool notes )
    {
        var s = Start( )
            .Move( 80, 80 )
            .Command( notes ? CommandNames.PasteAsNotes : CommandNames.PasteShapes );
        var read = Assert.Single( s.Effects.OfType<ReadPaste>( ) );
        s.Complete( read, new PastedCanvasText( s.Scene.Id, text, notes ) );

        return s;
    }
}
