using System.Collections.Immutable;
using SharpMarker.Domain;

namespace SharpMarker.TestSupport;

/// <summary>Sessions that grow the way long sessions do, for checks that an edit, undo or save costs what changed rather than the whole session.</summary>
public static class LargeSessions
{
    /// <summary>A pen stroke of <paramref name="points"/> points, laid out by <paramref name="index"/> so no two strokes match.</summary>
    public static StrokeShape Stroke( int index, int points = 50, float x = 0 ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = default,
        Style = Style,
        Points =
        [
            .. Enumerable
                .Range( 0, points )
                .Select( point => new Point2( x + index % 100 * 10 + point, index / 100 * 10 + point % 7 ) )
        ]
    };

    /// <summary>An image object showing <paramref name="asset"/>.</summary>
    public static ImageShape Image( AssetId asset ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = default,
        Style = Style,
        Asset = asset,
        Size = new( 10, 10 )
    };

    /// <summary>The metadata of a small PNG named by <paramref name="index"/>.</summary>
    public static AssetInfo Asset( int index ) => new( new( index.ToString( "x64" ) ), "image/png", 10, 10, 1024 );

    /// <summary>A page of <paramref name="shapes"/> strokes on Whiteboard.</summary>
    public static Scene Page( string name, int shapes, int points = 50 ) => Scene.Create( name, board: BoardId.Whiteboard ) with
    {
        Shapes = [.. Enumerable.Range( 0, shapes ).Select( index => ( Shape ) Stroke( index, points ) )]
    };

    /// <summary>
    /// A session of <paramref name="pages"/> Whiteboard pages of <paramref name="shapes"/> strokes, the first shown, each with
    /// <paramref name="steps"/> strokes committed into its history, and, if asked, an image object on every page.
    /// </summary>
    public static Session Build( ShapeKindRegistry kinds, int pages, int shapes, int steps, int points = 50, bool images = false )
    {
        var built = Enumerable
            .Range( 0, pages )
            .Select( page => Page( "Page " + (page + 1), shapes, points ) )
            .ToArray( );

        var session = Session
            .Create( )
            .WithPages( built );

        if ( images )
        {
            var assets = Enumerable
                .Range( 0, pages )
                .ToImmutableDictionary( index => Asset( index ).Id, Asset );

            session = session with { Document = session.Document with { Assets = assets } };
            for ( var page = 0; page < pages; page++ )
            {
                session = Commit( session, built[page].Id, Image( Asset( page ).Id ), kinds );
            }
        }

        foreach ( var page in built )
        {
            for ( var step = 0; step < steps; step++ )
            {
                session = Commit( session, page.Id, Stroke( shapes + step, points ), kinds );
            }
        }

        return session;
    }

    /// <summary>The session with <paramref name="shape"/> added to a page through history, as a drawn stroke is.</summary>
    public static Session Commit( Session session, SceneId page, Shape shape, ShapeKindRegistry kinds )
    {
        var scene = session.Document.Scenes.Single( item => item.Id == page );
        var committed = HistoryEdits.Commit( session, page, scene with { Shapes = scene.Shapes.Add( shape ) }, "Draw", kinds, cap: HistoryEdits.MaximumSteps );
        if ( !committed.Success )
        {
            throw new InvalidOperationException( "The stroke was refused: " + committed.Refusal );
        }

        return committed.Value;
    }

    private static Style Style { get; } = ToolSettings
        .Create( )
        .StyleFor( Tool.Pen );
}
