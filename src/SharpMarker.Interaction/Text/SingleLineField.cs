using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Text;

/// <summary>A surface with a single-line text field, such as a name prompt or a search; pasted text finds the field through it.</summary>
internal interface ITextFieldSurface
{
    /// <summary>The field that typing goes to now, or null while the surface takes no text.</summary>
    SingleLineField? TextField { get; }
}

/// <summary>
/// One line of text with a caret, a selection and an input method's composition, which shows in place but is not part of the text until
/// it is committed. Line breaks and tabs become spaces, and an insertion stops at the longest length.
/// </summary>
internal sealed class SingleLineField
{
    private readonly int _maximum;

    private TextEditorBuffer _editor;

    private int _preeditCaret;

    private Rect2? _candidate;

    internal SingleLineField( string text = "", int maximum = TextLimits.MaximumCharacters )
    {
        _maximum = maximum;
        _editor = Editor( text );
    }

    /// <summary>Tells a pasted text which field asked for it.</summary>
    internal Guid Id { get; } = Guid.CreateVersion7( );

    /// <summary>Counts every change of the text, the caret or the composition, so a paste that arrives after one is dropped.</summary>
    internal int Version { get; private set; }

    internal string Text => _editor.Text;

    internal string Preedit { get; private set; } = "";

    internal int Caret => _editor.Caret;

    internal bool CaretAlternative => _editor.VisualHint?.Alternative == true;

    internal bool IsComposing => Preedit.Length > 0;

    /// <summary>The text as it shows, with the composition in place of the selection.</summary>
    internal string Composed => InlineTextFieldVisual.Compose( Text, Preedit, Caret, Anchor );

    private int Anchor => _editor.Anchor ?? _editor.Caret;

    /// <summary>Starts over with another text and no history, all of it selected or the caret at its end.</summary>
    internal void Set( string text, bool selected = false )
    {
        _editor = Editor( text );
        DropComposition( );
        if ( selected )
        {
            SelectAll( );
        }
    }

    internal void SelectAll( )
    {
        _editor.Select( 0, Text.Length );
        Version++;
    }

    /// <summary>Moves the caret to an offset, on the other side of a direction change when <paramref name="alternative"/>.</summary>
    internal void PlaceCaret( int offset, bool extend, bool alternative )
    {
        _editor.Move( offset, extend );
        _editor.VisualHint = new( 0, alternative );
        Version++;
    }

    internal void DropComposition( ) => Compose( "", 0, null );

    /// <summary>Makes the edit and says whether it changed the text, and not only the caret, the selection or the composition.</summary>
    internal bool Apply( FieldEdit edit )
    {
        var before = Text;
        Version++;
        switch ( edit )
        {
            case FieldEdit.Insert insert:
                _editor.Replace( SingleLine( insert.Text ) );
                break;
            case FieldEdit.Move move:
                _editor.Move( Target( move.To ), move.Extend );
                break;
            case FieldEdit.SelectAll:
                SelectAll( );
                break;
            case FieldEdit.Delete delete:
                _editor.Delete( delete.Backwards, delete.Word );
                break;
            case FieldEdit.Clear:
                SelectAll( );
                _editor.Replace( "" );
                break;
            case FieldEdit.Undo undo:
                _editor.Undo( undo.Redo );
                break;
            case FieldEdit.Compose compose:
                Compose( compose.Text, compose.Caret, compose.CandidateRect );
                break;
            case FieldEdit.Commit commit:
                _editor.ApplyCommit( SingleLine( commit.Text ), commit.DeleteBefore, commit.DeleteAfter, commit.ReplaceSelection, join: false );
                DropComposition( );
                break;
            case FieldEdit.DropComposition:
                DropComposition( );
                break;
        }

        return Text != before;
    }

    internal TextInputSnapshot Input( Rect2 bounds ) => new( Text, bounds, Caret, Anchor ) { CandidateRect = _candidate };

    internal InlineTextFieldVisual Visual( string placeholder, bool error = false, bool focused = true ) =>
        new( Text, Preedit, Caret, Anchor, placeholder, error, focused ) { PreeditCaret = _preeditCaret, CaretAlternative = CaretAlternative };

    private void Compose( string text, int caret, Rect2? candidate )
    {
        Preedit = SingleLine( text );
        _preeditCaret = caret;
        _candidate = candidate;
        Version++;
    }

    private int Target( CaretMove move ) => move switch
    {
        CaretMove.Previous => _editor.Previous( Caret ),
        CaretMove.Next => _editor.Next( Caret ),
        CaretMove.Start => 0,
        _ => Text.Length
    };

    private TextEditorBuffer Editor( string text ) => new( TextEdit.Truncate( SingleLine( text ), _maximum ), _maximum );

    private static string SingleLine( string text ) => text
        .ReplaceLineEndings( " " )
        .Replace( '\t', ' ' );
}
