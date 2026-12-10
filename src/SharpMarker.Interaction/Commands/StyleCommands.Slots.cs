using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Interaction.Commands;

internal sealed partial class StyleCommands
{
    /// <summary>A preset slot key, whose slot is the number its name ends in; the family takes only names that parse.</summary>
    private Outcome SlotCommand( string name )
    {
        _ = PresetSlotCommands.TryParse( name, out var index );
        var number = index + 1;
        var slot = State.StyleLibrary.PresetSlots[index];
        if ( name == PresetSlotCommands.Save( number ) )
        {
            slot = CaptureSlot( );
            State.StyleLibrary.SetSlot( index, slot );
            TellPreset( _owner.UiText.StyleNotices.SavedPreset( number, PresetSlotLabels.Describe( slot, _owner.UiText.Labels, _owner.UiText.Popup ) ) );

            return SaveSlots( );
        }

        if ( name == PresetSlotCommands.Clear( number ) )
        {
            if ( slot is null )
            {
                State.Notices.Tell( _owner.UiText.StyleNotices.PresetIsAlreadyEmpty( number ) );

                return Outcome.Consumed;
            }

            State.StyleLibrary.SetSlot( index, null );
            TellPreset( _owner.UiText.StyleNotices.ClearedPreset( number ) );

            return SaveSlots( );
        }

        if ( slot is null )
        {
            var save = PresetSlotLabels.Binding( Commands, PresetSlotCommands.Save( number ), _owner.UiText.Commands );
            State.Notices.Tell( _owner.UiText.StyleNotices.PresetIsEmptySavesTheCurrentTool( number, save ) );

            return Outcome.Consumed;
        }

        var temporary = _owner.TemporaryEraser.EndChoice( restore: true );
        if ( !State.Selection.IsEmpty )
        {
            // Keep the named preset's selection semantics, including its single undo step and repeat action.
            var preset = new ToolPreset( Guid.Empty, _owner.UiText.StyleNotices.Preset( number ), slot.Tool, slot.Style, slot.Text );

            return temporary.Combine( ApplyStylePreset( preset ) );
        }

        var result = temporary.Combine( _owner.CanvasCommands.ChooseTool( slot.Tool, note: slot.StickyNote ) );
        ApplySlotSettings( slot );
        TellPreset( _owner.UiText.StyleNotices.PresetDescription( number, PresetSlotLabels.Describe( slot, _owner.UiText.Labels, _owner.UiText.Popup ) ) );

        return result;
    }

    private Outcome SaveSlots( )
    {
        if ( !_owner.StyleLibraryAvailable )
        {
            State.Notices.Tell( _owner.UiText.StyleNotices.PresetChangedForThisRun );

            return Outcome.Consumed;
        }

        return Outcome.With( State.StyleLibrary.Save( ) with { AnnounceSuccess = false } );
    }

    private void TellPreset( string message )
    {
        if ( State.StyleLibrary.PresetToasts )
        {
            State.Notices.Tell( message );
        }
    }

    private void ApplySlotSettings( PresetSlot slot )
    {
        var tools = PresetSlotSettings.ApplyTools( slot, State.Session.Tools );

        _owner.Publisher.Publish( State.Session with { Tools = tools } );
        State.StyleLibrary.ForgetPreset( );
        if ( slot.RecognitionSensitivity is { } sensitivity )
        {
            State.Config = State.Config with { Drawing = State.Config.Drawing with { RecognitionSensitivity = sensitivity } };
        }

        if ( slot.Tool == Tool.Eraser )
        {
            State.EraserMode = slot.PixelEraser ? EraserMode.Pixel : EraserMode.Object;
        }

        if ( slot is { Tool: Tool.Eraser, PixelEraser: true } )
        {
            State.EraserShape = slot.RectangleEraser ? EraserShape.Rectangle : EraserShape.Round;
        }

        if ( slot.NoteColor is { } color )
        {
            State.NextNoteColor = color;
        }
    }

    private PresetSlot CaptureSlot( )
    {
        var tools = State.Session.Tools;
        var shape = State.PrimaryShape;
        var slot = PresetSnapshots.Capture( tools, shape );
        var note = shape is null ? State.StickyNoteArmed : slot.StickyNote;

        return slot with
        {
            RecognitionSensitivity = slot.Tool == Tool.ShapePen ? State.Config.Drawing.RecognitionSensitivity : null,
            PixelEraser = slot.Tool == Tool.Eraser && State.EraserMode == EraserMode.Pixel,
            RectangleEraser = slot.Tool == Tool.Eraser && State is { EraserMode: EraserMode.Pixel, EraserShape: EraserShape.Rectangle },
            StickyNote = slot.Tool == Tool.Text && note,
            NoteColor = note ? slot.Text.Background ?? State.NextNoteColor : null
        };
    }
}
