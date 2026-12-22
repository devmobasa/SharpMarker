using System.Collections.Immutable;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

internal sealed partial class BoardsPage
{
    IEnumerable<SaveProblem> ISettingsPage.DraftProblems => _cards
        .Select( card => card.Unsaved )
        .OfType<SaveProblem>( );

    /// <summary>A template whose id another one had is written once that one has given the id up.</summary>
    private void RetryTakenIds( ) => _cards.FindAll( card => card.HasTakenId ).ForEach( card => card.Retry( ) );

    internal BoardDraftState CaptureDrafts( ) => new( _made, [.. _cards.Select( card => card.CaptureDraft( ) )], SelectedId );

    internal void RestoreDrafts( BoardDraftState state )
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
        /// <summary>What is wrong with a draft that was not written.</summary>
        internal SaveProblem? Unsaved =>
            _shownProblem?.In( _page._text.Boards ) is { } text ? new( text, ConfiguratorSections.Boards, _id ) : null;

        internal bool HasTakenId => _shownProblem?.DuplicateId is not null;

        internal void Retry( ) => WriteOrExplain( _flagged ?? _name );

        internal BoardCardDraft CaptureDraft( ) => new( _id, Index, Number, _draft, _flagged?.Name, _shownProblem );

        internal void RestoreDraft( BoardCardDraft draft )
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
