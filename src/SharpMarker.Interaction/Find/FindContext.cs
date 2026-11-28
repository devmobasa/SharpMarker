using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Interaction.Find;

/// <summary>Find owns chrome state only. Navigating uses the existing page switch, and never commits a drawing.</summary>
internal sealed partial class FindContext( InteractionRuntime owner )
{
    private readonly PageTextIndex _index = new( );

    private string _query = "";

    private SceneId? _page;

    private SceneId? _shownPage;

    internal UiText UiText => owner.UiText;

    internal IFindPlacement Panels => owner.Panels;

    internal Viewport Viewport => owner.State.Viewport;

    internal SceneId Page => owner.State.Scene.Id;

    internal InteractionClock Clock => owner.State.Clock;

    /// <summary>
    /// Highlights stay off frames under modal or hiding surfaces, and while a page slides in: they mark where a match rests, which the
    /// sliding picture of the page has not reached yet.
    /// </summary>
    internal bool HideHighlights
    {
        get
        {
            var hidden = owner.CanvasView.HasSurfaceWith( SurfaceTraits.HidePresentation | SurfaceTraits.Modal );

            return hidden || IsPageSliding( );
        }
    }

    /// <summary>Whether a page is sliding in; the transition stays on the stack, finished, until the next one.</summary>
    private bool IsPageSliding( )
    {
        var surfaces = owner.State.Surfaces.Items;
        for ( var index = 0; index < surfaces.Count; index++ )
        {
            if ( surfaces[index] is PageTransitionSurface { IsTransitioning: true } )
            {
                return true;
            }
        }

        return false;
    }

    internal bool EditingText => owner.Text.Active is not null;

    internal Outcome FinishText( ) => owner.Text.FinishText( keep: true, exit: false );

    internal ImmutableArray<TextMatch> Matches { get; private set; } = [];

    internal int Current { get; private set; }

    internal bool IsLarge => _index.Entries.Length >= FindNames.LargeSessionEntries;

    internal bool IsFindKey( KeyEvent key ) => owner.Commands
        .Matches( key )
        .Any( command => command.Name == SharpMarker.Config.CommandNames.FindText );

    internal void Refresh( string query, bool allBoards )
    {
        var changed = _index.Refresh( owner.State );
        var scope = allBoards ? ( SceneId? ) null : Page;
        if ( IsSearchCurrent( changed, query, scope ) )
        {
            return;
        }

        var current = CurrentMatchOnShownPage( );
        _query = query;
        _page = scope;
        _shownPage = Page;
        Matches = Search( query, scope );
        Current = StartingMatch( );
        if ( current is not null )
        {
            var kept = IndexOfMatch( current );
            if ( kept >= 0 )
            {
                Current = kept;
            }
        }
    }

    private TextMatch? CurrentMatchOnShownPage( )
    {
        if ( Matches.IsEmpty || _shownPage != Page )
        {
            return null;
        }

        return Matches[Current];
    }

    private bool IsSearchCurrent( bool changed, string query, SceneId? scope )
    {
        return !changed && _query == query && _page == scope && _shownPage == Page;
    }

    private ImmutableArray<TextMatch> Search( string query, SceneId? page )
    {
        if ( query.Length == 0 )
        {
            return [];
        }

        query = FindTextFold.Fold( query );
        var found = ImmutableArray.CreateBuilder<TextMatch>( );
        foreach ( var entry in _index.Entries )
        {
            if ( IsMatch( entry, query, page ) )
            {
                found.Add( entry );
            }
        }

        return found.ToImmutable( );
    }

    private static bool IsMatch( TextMatch entry, string query, SceneId? page )
    {
        return (page is null || entry.Page == page) && entry.Text.Contains( query, StringComparison.OrdinalIgnoreCase );
    }

    internal Outcome Move( int direction )
    {
        if ( Matches.IsEmpty )
        {
            return Outcome.Consumed;
        }

        FinishGlide( );
        Current = (Current + direction + Matches.Length) % Matches.Length;
        var match = Matches[Current];
        var result = owner.Scenes.SwitchScene( match.Page );
        _shownPage = Page;
        Reveal( match.Bounds );

        return result;
    }

    internal void Close( )
    {
        FinishGlide( );
        owner.State.Surfaces.Remove( new( FindNames.Surface ) );
    }
}
