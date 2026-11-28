using SharpMarker.Domain;

namespace SharpMarker.TestSupport;

/// <summary>Sessions near the shared asset budgets, built through the real edits.</summary>
public static class BudgetSessions
{
    /// <summary>
    /// A 27 MiB image object on the first scene, three 27 MiB image scenes, the object cleared into history, then (unless told
    /// otherwise) a fourth image scene that fills the live budget the clear freed: 108 MiB live and 135 MiB retained.
    /// </summary>
    public static (Session Session, SceneId First) ClearedImageThenFullImport( ShapeKindRegistry kinds, bool importLast = true )
    {
        const long size = 27L * 1024 * 1024;
        var session = Session.Create( );
        var cleared = new AssetInfo( new( new string( 'c', 64 ) ), "image/png", 10, 10, size );
        var first = session.Document.Scenes[0] with
        {
            Shapes =
            [
                new ImageShape
                {
                    Id = ShapeId.New( ),
                    Style = session.Tools.StyleFor( Tool.Pen ),
                    Placement = default,
                    Asset = cleared.Id,
                    Size = new( 10, 10 )
                }
            ]
        };

        session = session with { Document = session.Document with { Scenes = [first], Assets = session.Document.Assets.SetItem( cleared.Id, cleared ) } };
        for ( var index = 0; index < 3; index++ )
        {
            session = ImageSceneEdits.Import( session, new( new( index.ToString( "x64" ) ), "image/png", 10, 10, size ), "Image", kinds ).Value;
        }

        session = HistoryEdits.Commit( session, first.Id, first with { Shapes = [] }, "Clear drawings", kinds ).Value;

        if ( importLast )
        {
            var imported = ImageSceneEdits.Import( session, new( new( new string( 'e', 64 ) ), "image/png", 10, 10, size ), "Fifth", kinds );
            if ( !imported.Success )
            {
                throw new InvalidOperationException( "The fifth image did not fit the live budget." );
            }

            session = imported.Value;
        }

        return (session with { Document = session.Document with { ActiveScene = first.Id } }, first.Id);
    }
}
