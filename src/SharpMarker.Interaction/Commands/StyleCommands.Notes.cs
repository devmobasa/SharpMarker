using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Runtime.Core;
using DomainTokens = global::SharpMarker.Domain;

namespace SharpMarker.Interaction.Commands;

internal sealed partial class StyleCommands
{
    internal const string NoteColorPrefix = "note_color_";

    /// <summary>The note colour commands, whose colour is the end of the name.</summary>
    private static bool IsNoteColor( string name ) => NoteColorOf( name ) is not null;

    private static NoteColor? NoteColorOf( string name ) =>
        name.StartsWith( NoteColorPrefix, StringComparison.Ordinal ) ? StickyNotes.Find( name[NoteColorPrefix.Length..] ) : null;

    /// <summary>
    /// A note colour recolours the note being typed, else the selected text, as one Style step. With neither, it chooses
    /// the next note's colour and arms Sticky note mode. The chosen colour is runtime-only. The family takes only names that name a colour.
    /// </summary>
    private Outcome ChooseNoteColor( string name )
    {
        if ( NoteColorOf( name ) is not { } choice )
        {
            return Outcome.Consumed;
        }

        var value = new PropertyValue.Color( choice.Color );
        State.NextNoteColor = choice.Color;
        if ( _owner.Text.Active is not null )
        {
            var edit = BeginStyleEdit( StyleTarget.TypedText );
            edit?.Preview( LocalNames.Background, value );

            return edit?.Commit( ) ?? Outcome.Consumed;
        }

        var selectedText = State.Scene.Shapes.Any( shape => State.Selection.Contains( shape.Id ) &&
                                                            State
                                                                .Kinds.For( shape )
                                                                .Properties( shape )
                                                                .Fields.Any( field => field.Id.Value == DomainTokens.DrawingPropertyNames.Background ) );

        if ( selectedText )
        {
            return ApplyProperty( DomainTokens.DrawingPropertyNames.Background, value );
        }

        return State.StickyNoteArmed ? Outcome.Consumed : _owner.CanvasCommands.ChooseTool( Tool.Text, note: true );
    }
}

file static class LocalNames
{
    internal const string Background = "background";
}
