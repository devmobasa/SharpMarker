using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

public sealed partial class ScreenQuestion
{
    internal const int MaximumNoteCharacters = 120;

    private static readonly SurfaceId NoteEditor = new( QuestionNames.NoteEditor );

    private ShapeId? LastMark( )
    {
        var newest = -1;
        ShapeId? last = null;
        foreach ( var shape in _owner.State.Scene.Shapes )
        {
            if ( _drawingOrder.TryGetValue( shape.Id, out var index ) && index > newest )
            {
                last = shape.Id;
                newest = index;
            }
        }

        return last;
    }

    private bool CanTargetMark => _stage is QuestionStage.Marking &&
                                    _owner.State.Viewport.Frozen is { Verified: true } &&
                                    !_owner.State.Scene.Shapes.IsEmpty;

    internal Outcome EditMarkNote( )
    {
        if ( !CanOpenMarkEditor( ) || (_owner.State.Primary ?? LastMark( )) is not { } mark )
        {
            return Outcome.Consumed;
        }

        var state = _owner.State;
        var note = state.Scene.QuestionNotes.GetValueOrDefault( mark, "" );
        var anchor = MarkEditorAnchor( mark );
        var text = _owner.UiText.Capture;

        return _owner.Chrome.OpenInlinePrompt( NoteEditor.Value,
            new( anchor, note, MaximumNoteCharacters, text.MarkNotePlaceholder, text.MarkNoteHint, text.MarkNoteLengthLimit( MaximumNoteCharacters ) ),
            value => SaveMarkNote( mark, value ) );
    }

    private bool CanOpenMarkEditor( ) => CanTargetMark && !_owner.Router.AcceptsText &&
                                           !_owner.Canvas.HasGesture && !_owner.Router.ButtonsHeld && !_owner.Canvas.HasFreeformDraft;

    private Rect2 MarkEditorAnchor( ShapeId id )
    {
        var state = _owner.State;
        if ( state.Config.Daemon.ShowQuestionMarkNumbers && MarkNumbers( )?.BadgeBounds( id ) is { } badge )
        {
            return badge;
        }

        if ( state.Index.TryGet( id, out var shape ) && shape is not null )
        {
            return state.Viewport.ToScreen( state.Kinds.WorldBounds( shape, state.ShapeContext ) );
        }

        return default;
    }

    private Outcome SaveMarkNote( ShapeId id, string value )
    {
        var state = _owner.State;
        if ( _stage is not QuestionStage.Marking || !state.Index.TryGet( id, out _ ) )
        {
            return Outcome.Consumed;
        }

        var scene = state.Scene;
        var notes = value.Length == 0 ? scene.QuestionNotes.Remove( id ) : scene.QuestionNotes.SetItem( id, value );

        return _owner.Publisher.CommitScene( scene with { QuestionNotes = notes }, _owner.UiText.Capture.MarkNoteAction );
    }
}
