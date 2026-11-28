using SharpMarker.Domain;

namespace SharpMarker.Interaction.Runtime.Host;

internal sealed partial class InteractionRuntime
{
    private const int PagesRemembered = 8;

    private readonly List<SceneId> _pageTrail = [];

    /// <summary>
    /// The pages last left, latest first, leaving out the one shown and any that are gone. They last for this run: they are a way back, not part of the
    /// drawing.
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

    private bool IsOtherPage( SceneId page ) => page != State.Scene.Id && HoldsPage( page );

    private bool HoldsPage( SceneId page )
    {
        foreach ( var scene in State.Session.Document.Scenes )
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
        if ( page == State.Scene.Id )
        {
            return;
        }

        _pageTrail.Remove( page );
        _pageTrail.Insert( 0, page );
        if ( _pageTrail.Count > PagesRemembered )
        {
            _pageTrail.RemoveAt( PagesRemembered );
        }
    }
}
