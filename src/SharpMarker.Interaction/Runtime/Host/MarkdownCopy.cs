using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>Clipboard scope and admission stay on the owner thread; the executor writes only the formatted text.</summary>
internal static class MarkdownCopy
{
    internal static Outcome Start( AppState state, UiText text )
    {
        var selected = ClipboardSelection.Read( state );

        var ids = selected
            .Select( shape => shape.Id )
            .ToImmutableArray( );

        var page = PageMarkdown.Format( state.Scene, state.Kinds, state.ShapeContext, ids, hiddenText: text.Capture.HiddenText );
        if ( page.ItemCount == 0 )
        {
            state.Notices.Tell( text.CommandPanel.Markdown[MarkdownTextKey.Empty] );

            return Outcome.Consumed;
        }

        var admission = state.Operations.Admit( OperationSlot.ShapeClipboard, text.Operations );
        if ( !admission.Accepted )
        {
            state.Notices.Tell( admission.Refusal ?? text.Operations.Finish );

            return Outcome.Consumed;
        }

        return Outcome.With( new CopyMarkdown( admission.Id, page.Text, page.ItemCount ) );
    }
}

/// <summary>The same group expansion applies to structured and Markdown copies.</summary>
internal static class ClipboardSelection
{
    internal static ImmutableArray<Shape> Read( AppState state )
    {
        var ids = state
            .Index.ExpandGroups( state.Selection )
            .ToHashSet( );

        return state.Scene.Shapes
            .Where( shape => ids.Contains( shape.Id ) )
            .ToImmutableArray( );
    }
}
