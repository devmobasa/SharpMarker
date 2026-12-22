using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

internal sealed partial class RenderProfilesPage
{
    internal sealed record DraftState( int NextNumber, ImmutableArray<CardDraft> Cards );

    internal sealed record CardDraft( string SavedId, RenderProfileConfig Value, int Number, int NextMappingNumber,
        ImmutableArray<int> MappingNumbers, RenderProfileProblem? Problem, bool Editing = false );

    private readonly List<ProfileCard> _editors = [];

    IEnumerable<SaveProblem> ISettingsPage.DraftProblems => _editors
        .Select( card => card.Unsaved )
        .OfType<SaveProblem>( );

    /// <summary>A profile whose id another one had is written once that one has given the id up.</summary>
    private void RetryTakenIds( )
    {
        foreach ( var card in _editors.Where( card => card.HasTakenId ).ToArray( ) )
        {
            card.Retry( );
        }
    }

    internal DraftState CaptureDrafts( ) => new( _made, [.. _editors.Select( card => card.CaptureDraft( ) )] );

    internal void RestoreDrafts( DraftState state )
    {
        _cards.Children.Clear( );
        _builtIns.Clear( );
        _editors.Clear( );
        foreach ( var (preview, _) in _previews )
        {
            preview.Dispose( );
        }

        _previews.Clear( );
        AddBuiltIns( );
        _made = state.NextNumber;
        foreach ( var draft in state.Cards )
        {
            var card = new ProfileCard( this, draft );
            _editors.Add( card );
            _cards.Children.Add( card.View );
        }

        ShowActiveCards( );
    }
}
