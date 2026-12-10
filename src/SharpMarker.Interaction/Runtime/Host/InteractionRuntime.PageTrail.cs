using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

public sealed record SavePaletteRecents( PaletteRecents Recents ) : Effect;

internal sealed partial class InteractionRuntime
{
    internal PaletteHistory PaletteHistory { get; }
}

/// <summary>The profile's recent commands and the current drawing's recent pages. Only the owner thread changes the lists.</summary>
internal sealed class PaletteHistory( InteractionRuntime owner )
{
    private readonly List<SceneId> _pageTrail = [];

    private readonly List<CommandId> _recent = [];

    private bool _recentsChanged;

    internal IReadOnlyList<CommandId> Recent => _recent;

    /// <summary>
    /// The pages last left, latest first, leaving out the one shown and any that are gone. The profile keeps them as a way back.
    /// </summary>
    internal IEnumerable<SceneId> RecentPages => _pageTrail.Where( IsOtherPage );

    /// <summary>Whether there is a page to go back to. Every availability check asks, so it walks the trail in place.</summary>
    internal bool HasRecentPage
    {
        get
        {
            foreach ( var page in _pageTrail )
            {
                if ( IsOtherPage( page ) )
                {
                    return true;
                }
            }

            return false;
        }
    }

    private Document SessionDocument => owner.Publisher.Question?.BeforeSession.Document ?? owner.State.Session.Document;

    private bool IsOtherPage( SceneId page ) => page != SessionDocument.Active.Id && HoldsPage( page );

    private bool HoldsPage( SceneId page ) => HoldsPage( SessionDocument, page );

    private static bool HoldsPage( Document document, SceneId page )
    {
        foreach ( var scene in document.Scenes )
        {
            if ( scene.Id == page )
            {
                return true;
            }
        }

        return false;
    }

    internal void NotePageLeft( SceneId page )
    {
        if ( page == owner.State.Scene.Id )
        {
            return;
        }

        _recentsChanged |= MoveToFront( _pageTrail, page, PaletteRecents.PageLimit );
    }

    internal void NotePaletteCommand( CommandId id ) => _recentsChanged |= MoveToFront( _recent, id, PaletteRecents.CommandLimit );

    private static bool MoveToFront<T>( List<T> recent, T item, int limit )
    {
        if ( recent.Count > 0 && EqualityComparer<T>.Default.Equals( recent[0], item ) )
        {
            return false;
        }

        recent.Remove( item );
        recent.Insert( 0, item );
        if ( recent.Count > limit )
        {
            recent.RemoveAt( limit );
        }

        return true;
    }

    internal void RestorePaletteRecents( PaletteRecents recents )
    {
        var known = recents.Normalize( );
        _recent.Clear( );
        _recent.AddRange( known.Commands.Select( name => new CommandId( name ) ) );
        _pageTrail.Clear( );
        _pageTrail.AddRange( known.Pages.Select( page => new SceneId( Guid.Parse( page ) ) ).Where( HoldsPage ).Take( PaletteRecents.PageLimit ) );
        _recentsChanged = false;
    }

    internal Outcome SaveChangedRecents( Outcome result )
    {
        if ( !_recentsChanged )
        {
            return result;
        }

        _recentsChanged = false;
        var recents = RecentsFor( owner.PersistenceSnapshot.Document );

        return result.Combine( Outcome.With( new SavePaletteRecents( recents ) ) );
    }

    private PaletteRecents RecentsFor( Document document )
    {
        var pages = _pageTrail
            .Where( page => HoldsPage( document, page ) )
            .Select( page => page.Value.ToString( ) );

        return new( [.. _recent.Select( id => id.Value )], [.. pages] );
    }
}
