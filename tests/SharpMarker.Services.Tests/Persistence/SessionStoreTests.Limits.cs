using System.Collections.Immutable;
using System.Text.Json;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Services.Tests;

public sealed partial class SessionStoreTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ReadsAndSavesKeepOverfullPagesGroupsAndHistoryIncludingDeletedPagesAndBoards( bool backup )
    {
        var path = Path.Combine( _root, "limits.wayscriber" );
        var session = Session.Create( );
        session = DrawOverfullPage( session );
        var page = session.Document.Active;
        session = DocumentEdits.Create( session ).Value;
        session = DrawOverfullPage( session );
        session = DocumentEdits.Delete( session, session.Document.ActiveScene, DateTimeOffset.UnixEpoch ).Value;
        session = DocumentEdits.Create( session, BoardId.Whiteboard ).Value;
        session = DrawOverfullPage( session );
        session = BoardEdits.Delete( session, BoardId.Whiteboard, DateTimeOffset.UnixEpoch ).Value;

        session = session with { Document = session.Document.Activate( page.Id ) };
        var policy = new SessionStorePolicy { MaximumShapesPerPage = 1 };
        using var limited = new SessionStore( path, policy: policy );
        using var originalStore = new SessionStore( path );
        var saved = originalStore.Save( session, 0 );
        Assert.Null( saved.Error );
        using var written = saved.Value!;
        var readPath = backup ? path + ".bak" : path;
        if ( backup )
        {
            File.Move( path, readPath );
        }

        var bytes = File.ReadAllBytes( readPath );
        var result = limited.Load( );
        using var loaded = result.Value;
        Assert.True( result.Success );
        Assert.Equal( backup, result.RecoveredFromBackup );
        Assert.Equal( new ShapesOverLimit( 3, 1 ), loaded!.ShapesOverLimit );
        Assert.Equal( bytes, File.ReadAllBytes( readPath ) );
        AssertWholeSession( session, loaded );
        var nextSave = limited.SaveRetained( loaded, null );
        using var rewritten = nextSave.Value;
        Assert.Null( nextSave.Error );
        using var inspected = limited.Inspect( ).Value!;
        AssertWholeSession( session, inspected );
    }

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void SavesTrimEachHistoryStackToTheNewestConfiguredDepthWithoutTrimmingTheSessionInMemory( bool persist )
    {
        var session = Session.Create( );
        var kinds = KindCatalog.Create( );
        var page = session.Document.Active;
        session = HistoryEdits.Commit( session, page.Id, page with { Shapes = [LimitBox( session, 0 ), LimitBox( session, 1 ), LimitBox( session, 2 )] },
            "Draw", kinds ).Value;
        for ( var index = 0; index < 8; index++ )
        {
            var after = session.Document.Active with { Name = "Page " + index };
            session = HistoryEdits.Commit( session, page.Id, after, "Name " + index, kinds ).Value;
        }

        for ( var index = 0; index < 4; index++ )
        {
            session = HistoryEdits.Undo( session, page.Id, kinds ).Value;
        }

        var policy = new SessionStorePolicy { MaximumShapesPerPage = 1, MaximumPersistedUndoDepth = 2, PersistHistory = persist };
        using var store = new SessionStore( Path.Combine( _root, "history-limit.wayscriber" ), policy: policy );
        using var saved = store.Save( session, 0 ).Value!;
        Assert.Equal( 5, saved.Session.Histories[page.Id].Undo.Length );
        Assert.Equal( 4, saved.Session.Histories[page.Id].Redo.Length );
        using var loaded = store.Load( ).Value!;
        Assert.Equal( saved.Session.Document.Active.Shapes, loaded.Session.Document.Active.Shapes );
        Assert.Equal( 3, loaded.Session.Document.Active.Shapes.Length );
        var history = loaded.Session.Histories[page.Id];
        Assert.Equal( persist ? 2 : 0, history.Undo.Length );
        Assert.Equal( persist ? 2 : 0, history.Redo.Length );
        if ( persist )
        {
            Assert.Equal( ["Name 2", "Name 3"], history.Undo.Select( step => step.Label ) );
            Assert.Equal( ["Name 5", "Name 4"], history.Redo.Select( step => step.Label ) );
            Assert.True( HistoryEdits.Undo( loaded.Session, page.Id, kinds ).Success );
            Assert.True( HistoryEdits.Redo( loaded.Session, page.Id, kinds ).Success );
        }
    }

    [Fact]
    public void NullDepthFollowsTheConfiguredRuntimeLimitAndAnExplicitDepthCannotExceedIt( )
    {
        var config = new AppConfig { Drawing = new( ) { UndoLimit = 20 } };
        Assert.Equal( 20, SessionStorePolicy.From( config ).MaximumPersistedUndoDepth );
        config = config with { Session = config.Session with { MaxPersistedUndoDepth = 100 } };
        Assert.Equal( 20, SessionStorePolicy.From( config ).MaximumPersistedUndoDepth );
        config = config with { Session = config.Session with { MaxPersistedUndoDepth = 10 } };
        Assert.Equal( 10, SessionStorePolicy.From( config ).MaximumPersistedUndoDepth );
    }

    [Theory]
    [InlineData( null, 90 )]
    [InlineData( 75, 75 )]
    public void ConfiguredDepthAboveFiftySurvivesARestart( int? depth, int expected )
    {
        var config = new AppConfig { Drawing = new( ) { UndoLimit = 90 }, Session = new( ) { MaxPersistedUndoDepth = depth } };
        var session = Session.Create( );
        var page = session.Document.ActiveScene;
        var kinds = KindCatalog.Create( );
        for ( var index = 0; index < 110; index++ )
        {
            var after = session.Document.Active with { Name = "Page " + index };
            session = HistoryEdits.Commit( session, page, after, "Name " + index, kinds ).Value;
        }

        using var store = new SessionStore( Path.Combine( _root, "deep-history.wayscriber" ), policy: SessionStorePolicy.From( config ) );
        using var saved = store.Save( session, 0 ).Value!;
        using var loaded = store.Load( ).Value!;
        Assert.Equal( expected, loaded.Session.Histories[page].Undo.Length );
        Assert.Equal( "Name " + (110 - expected), loaded.Session.Histories[page].Undo[0].Label );
    }

    private static RectangleShape LimitBox( Session session, int index ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( new( index * 20, 150 ), 0 ),
        Size = new( 10, 10 ),
        Style = session.Tools.StyleFor( Tool.Rectangle )
    };

    private static Session DrawOverfullPage( Session session )
    {
        var page = session.Document.Active;
        var group = GroupId.New( );
        var shapes = Enumerable
            .Range( 0, 3 )
            .Select( index => ( Shape ) (LimitBox( session, index ) with { Group = group }) )
            .ToImmutableArray( );

        var kinds = KindCatalog.Create( );
        session = HistoryEdits.Commit( session, page.Id, page with { Shapes = shapes }, "Draw", kinds ).Value;
        session = HistoryEdits.Commit( session, page.Id, session.Document.Active with { Name = "Renamed" }, "Rename", kinds ).Value;

        return HistoryEdits.Undo( session, page.Id, kinds ).Value;
    }

    private static void AssertWholeSession( Session expected, StoredSession actual )
    {
        using var before = JsonDocument.Parse( SessionCodec.Encode( expected, 1, actual.AssetsDir, actual.SavedAtUtc ) );
        using var after = JsonDocument.Parse( SessionCodec.Encode( actual.Session, 1, actual.AssetsDir, actual.SavedAtUtc ) );
        Assert.True( JsonElement.DeepEquals( before.RootElement, after.RootElement ) );
    }
}
