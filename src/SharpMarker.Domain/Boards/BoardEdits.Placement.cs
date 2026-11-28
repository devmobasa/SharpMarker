namespace SharpMarker.Domain;

public static partial class BoardEdits
{
    /// <summary>Inserts a page beside a sibling without changing ids, histories or the active page.</summary>
    public static EditResult<Session> PlacePage( Session session, SceneId page, SceneId anchor, bool after )
    {
        var scenes = session.Document.Scenes;
        var source = scenes.FirstOrDefault( scene => scene.Id == page );
        var target = scenes.FirstOrDefault( scene => scene.Id == anchor );
        if ( source is null || target is null || source.Board != target.Board )
        {
            return new( session, EditRefusal.MissingTarget );
        }

        if ( page == anchor )
        {
            return new( session );
        }

        var placed = scenes.Remove( source );
        var index = placed.IndexOf( target ) + (after ? 1 : 0);

        return new( session with { Document = session.Document with { Scenes = placed.Insert( index, source ) } } );
    }
}
