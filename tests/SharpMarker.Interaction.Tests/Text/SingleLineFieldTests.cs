using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Text;

namespace SharpMarker.Interaction.Tests;

/// <summary>The single-line field that the prompts, the searches and the filters share.</summary>
public sealed class SingleLineFieldTests
{
    [Theory]
    [InlineData( "👩‍👩‍👧" )]
    [InlineData( "🙂" )]
    [InlineData( "🇩🇪" )]
    [InlineData( "e\u0301" )]
    public void BackspaceRemovesAWholeCharacterAsItShows( string character )
    {
        var field = new SingleLineField( "a" + character );

        Assert.True( field.Apply( Key( KeyCode.Backspace ) ) );

        Assert.Equal( "a", field.Text );
    }

    [Fact]
    public void ACompositionStandsInForTheSelectionUntilItIsCommittedOrDropped( )
    {
        var field = new SingleLineField( );
        field.Set( "Page 1", selected: true );

        Assert.False( field.Apply( new FieldEdit.Compose( "zhong", 5, new Rect2( 1, 2, 3, 4 ) ) ) );
        Assert.Equal( ("Page 1", "zhong"), (field.Text, field.Composed) );
        Assert.Equal( new Rect2( 1, 2, 3, 4 ), field.Input( default ).CandidateRect );

        field.Apply( new FieldEdit.DropComposition( ) );

        Assert.Equal( ("Page 1", "Page 1"), (field.Text, field.Composed) );
        Assert.Null( field.Input( default ).CandidateRect );

        Assert.True( field.Apply( new FieldEdit.Commit( "中文", 0, 0, true ) ) );
        Assert.Equal( ("中文", "中文"), (field.Text, field.Composed) );
    }

    [Fact]
    public void LineBreaksAndTabsBecomeSpaces( )
    {
        var field = new SingleLineField( "one\ntwo" );

        field.Apply( new FieldEdit.Commit( "\tthree\r\nfour", 0, 0, true ) );

        Assert.Equal( "one two three four", field.Text );
    }

    [Fact]
    public void AnInsertionStopsAtTheLongestLengthWithoutSplittingACharacter( )
    {
        var field = new SingleLineField( "abc", maximum: 5 );

        field.Apply( new FieldEdit.Insert( "d🙂" ) );

        Assert.Equal( "abcd", field.Text );
        Assert.Equal( "abcde", new SingleLineField( "abcdefg", maximum: 5 ).Text );
    }

    [Fact]
    public void KeysMoveSelectUndoAndClear( )
    {
        var field = new SingleLineField( "one two" );

        field.Apply( Key( KeyCode.Home ) );
        field.Apply( Key( KeyCode.ArrowRight, Modifiers.Shift ) );
        field.Apply( Key( KeyCode.O, text: "O" ) );
        Assert.Equal( "One two", field.Text );

        field.Apply( Key( KeyCode.End ) );
        field.Apply( Key( KeyCode.Backspace, Modifiers.Ctrl ) );
        Assert.Equal( "One ", field.Text );

        field.Apply( Key( KeyCode.Z, Modifiers.Ctrl ) );
        Assert.Equal( "One two", field.Text );

        field.Apply( Key( KeyCode.Z, Modifiers.Ctrl | Modifiers.Shift ) );
        Assert.Equal( "One ", field.Text );

        field.Apply( Key( KeyCode.U, Modifiers.Ctrl ) );
        Assert.Equal( "", field.Text );
    }

    [Theory]
    [InlineData( KeyCode.Z, Modifiers.Ctrl | Modifiers.Alt )]
    [InlineData( KeyCode.A, Modifiers.Ctrl | Modifiers.Alt )]
    [InlineData( KeyCode.F5, Modifiers.None )]
    public void OtherShortcutsAreNotEdits( KeyCode key, Modifiers mods ) => Assert.Null( FieldInput.Key( Press( key, mods ) ) );

    [Fact]
    public void WhileComposingEveryKeyBelongsToTheInputMethod( )
    {
        Assert.IsType<FieldEdit.DropComposition>( FieldInput.Composition( Press( KeyCode.Escape ), composing: true ) );
        Assert.IsType<FieldEdit.KeepComposition>( FieldInput.Composition( Press( KeyCode.Enter ), composing: true ) );
        Assert.Null( FieldInput.Composition( Press( KeyCode.Enter ), composing: false ) );
    }

    private static FieldEdit Key( KeyCode key, Modifiers mods = Modifiers.None, string text = "" )
    {
        var edit = FieldInput.Key( Press( key, mods, text ) );
        Assert.NotNull( edit );

        return edit;
    }

    private static KeyEvent Press( KeyCode key, Modifiers mods = Modifiers.None, string text = "" ) => new( 0, key, text, true, false, mods );
}
