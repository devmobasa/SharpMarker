using System.Collections.Immutable;
using SharpMarker.Config;

namespace SharpMarker.Interaction.Chrome;

/// <summary>One source of live tool drag labels for the recorder, toolbar, palette and keyboard sheets.</summary>
public static class ToolDragShortcuts
{
    public static ImmutableArray<string> ForCommand( DrawingConfig drawing, CommandId command, DragShortcutText text )
    {
        if ( DragShortcutBindings.ToolFor( command ) is not { } tool )
        {
            return [];
        }

        return [.. DragShortcutBindings.ForTool( drawing, tool ).Select( text.Gesture )];
    }

    internal static string WithKeys( DrawingConfig drawing, CommandId command, DragShortcutText text, string keys )
    {
        var drags = ForCommand( drawing, command, text );
        if ( drags.IsEmpty )
        {
            return keys;
        }

        return string.Join( " / ", keys.Length == 0 ? drags : drags.Insert( 0, keys ) );
    }
}
