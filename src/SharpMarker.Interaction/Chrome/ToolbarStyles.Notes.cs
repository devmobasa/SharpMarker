using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Widgets;
using DomainTokens = global::SharpMarker.Domain;

namespace SharpMarker.Interaction.Chrome;

internal static partial class ToolbarStyles
{
    /// <summary>
    /// The Text tool offers the Sticky note toggle. Note colours appear for armed note mode and for typed or selected text
    /// that already has a background.
    /// </summary>
    private static void AddNoteControls(
        List<Widget> items, Shape? primary, ImmutableArray<PropertySpec>? fields, ToolSettings tools, IToolbarStylesContext app )
    {
        if ( primary is null && tools.CurrentTool == Tool.Text )
        {
            items.Add( new Toggle( LocalNames.StickyNote, LocalNames.ToolbarStickyNote, app.StickyNoteArmed )
            {
                Look = WidgetLook.Check,
                Label = app.UiText.ToolbarStyles.StickyNote,
                Hint = app.UiText.ToolbarStyles.StickyNoteClickToPlace,
                PreferredWidth = 94
            } );
        }

        var background = (fields?.FirstOrDefault( field => field.Id.Value == DomainTokens.DrawingPropertyNames.Background )
            ?.Value as PropertyValue.Color)?.Value;

        var chosen = primary is not null ? background : app.StickyNoteArmed ? app.NextNoteColor : null;
        if ( chosen is null )
        {
            return;
        }

        // As the Color button leads the quick colours, a colour button leads the note colours and opens the picker on the background.
        items.Add( new Button( WidgetIds.BackgroundColor, WidgetCommands.ToolbarNoteColor )
        {
            Label = app.UiText.ToolbarStyles.NoteColor,
            Hint = app.UiText.ToolbarStyles.NoteColorChooseAnyColor,
            Color = chosen,
            PreferredWidth = 36
        } );

        foreach ( var note in StickyNotes.Colors )
        {
            items.Add( new Toggle( WidgetIds.Note + note.Key, StyleCommands.NoteColorPrefix + note.Key, note.Color == chosen )
            {
                Label = app.UiText.Labels.Colors[note.Color],
                Hint = app.UiText.Properties.Note( app.UiText.Labels.Colors[note.Color] ),
                Color = note.Color,
                Look = WidgetLook.Chip,
                PreferredWidth = ChipWidth
            } );
        }
    }
}

file static class LocalNames
{
    internal const string StickyNote = "sticky-note";

    internal const string ToolbarStickyNote = "toolbar.sticky-note";
}
