using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Spikes;

internal static class SessionPersistenceContracts
{
    internal static void Verify( )
    {
        var session = Session.Create( );
        var stroke = new StrokeShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = session.Tools.StyleFor( Tool.Pen ),
            Points = [new( 1, 2 ), new( 3, 4 )],
            Pressure = [0.2f, 0.8f]
        };

        var scene = session.Document.Scenes[0] with { Shapes = [stroke], Background = new BoardBackground( new Rgba( 1, 2, 3 ) ) };
        session = HistoryEdits.Commit( session, scene.Id, scene, "Draw", KindCatalog.Create( ) ).Value;

        var bytes = SessionCodec.Encode( session, 7, "Native.assets", DateTimeOffset.UnixEpoch );
        var loaded = SessionCodec.Decode( bytes );
        if ( !loaded.Success ||
             loaded.Value!.Revision != 7 ||
             !SceneEquality.Equivalent( scene, loaded.Value.Session.Document.Scenes[0], KindCatalog.Create( ) ) )
        {
            throw new InvalidOperationException( "Native session codec round trip failed." );
        }

        var undo = HistoryEdits.Undo( loaded.Value.Session, scene.Id, KindCatalog.Create( ) );
        if ( !undo.Success || !undo.Value.Document.Scenes[0].Shapes.IsEmpty )
        {
            throw new InvalidOperationException( "Native history replay failed." );
        }

        if ( SessionCodec.Decode( "{\"kind\":\"legacy\",\"schemaVersion\":1}"u8 )
                 .Error !=
             SharpMarker.Services.Persistence.LoadError.WrongKind )
        {
            throw new InvalidOperationException( "Native session header guard failed." );
        }

        var root = Directory.CreateTempSubdirectory( "sharp-next-native-store-" );
        try
        {
            var store = new SessionStore( Path.Combine( root.FullName, "Démo.wayscriber" ) );
            if ( !store.Save( session, 0 )
                     .Success ||
                 !store.Load( )
                     .Success ||
                 !store.Save( session, 1 )
                     .Success )
            {
                throw new InvalidOperationException( "Native durable store failed." );
            }

            var catalogue = new SessionCatalogue( Path.Combine( root.FullName, "sessions.json" ) );
            var operations = new SessionOperations( catalogue: catalogue );
            var copied = operations.SaveAs( store, store.Load( )
                .Value!, Path.Combine( root.FullName, "Copy.wayscriber" ) );

            if ( !copied.Success ||
                 catalogue.Load( )
                     .Entries.Length !=
                 1 ||
                 !operations.Open( copied.Active!.Path )
                     .Success )
            {
                throw new InvalidOperationException( "Native named-session contracts failed." );
            }
        }
        finally
        {
            root.Delete( recursive: true );
        }

        Console.WriteLine( "Native session codec contracts passed." );
    }
}
