using System.Collections.Immutable;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

internal sealed partial class BoardsPage
{
    internal sealed record DraftState( int NextNumber, ImmutableArray<CardDraft> Cards, string? SelectedId );

    internal sealed record CardDraft( string SavedId, int Index, int Number, BoardTemplateConfig Value, string? Flagged, CardProblem? Problem );

    /// <summary>The validation kind or the conflicting id, captured when the warning was shown.</summary>
    internal sealed record CardProblem( BoardTemplateProblem? Kind, string? DuplicateId = null );

    internal DraftState CaptureDrafts( ) => new( _made, [.. _cards.Select( card => card.CaptureDraft( ) )], SelectedId );

    internal void RestoreDrafts( DraftState state )
    {
        _templates.Children.Clear( );
        _cards.Clear( );
        _made = state.NextNumber;
        foreach ( var draft in state.Cards )
        {
            var card = new TemplateCard( this, draft.Index, draft.Value, draft.Number );
            card.RestoreDraft( draft );
            _cards.Add( card );
        }

        _selectedId = state.SelectedId;
        _selected = null;
        ReconcileGallery( );
    }

    private sealed partial class TemplateCard
    {
        internal CardDraft CaptureDraft( ) => new( _id, Index, Number, _draft, _flagged?.Name, _shownProblem );

        internal void RestoreDraft( CardDraft draft )
        {
            _id = draft.SavedId;
            if ( draft.Flagged is null )
            {
                return;
            }

            var field = View
                .GetLogicalDescendants( )
                .OfType<Control>( )
                .FirstOrDefault( control => control.Name == draft.Flagged );
            if ( field is null )
            {
                return;
            }

            Show( field, draft.Problem );
        }
    }
}
