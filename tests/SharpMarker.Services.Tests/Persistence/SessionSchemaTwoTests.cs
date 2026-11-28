using System.Collections.Immutable;
using System.Text.Json.Nodes;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Services.Tests;

/// <summary>
/// Schema 2 through the codec: boards with their looks, pens and pages, a deleted board, deleted pages, page offsets and page histories. The
/// fixture is a session written in schema 2 and kept, so that a later schema keeps reading it. Set WAYSCRIBER_FIXTURE_OUTPUT to write it
/// again from <see cref="Boards"/>.
/// </summary>
public sealed class SessionSchemaTwoTests
{
    private static readonly ShapeKindRegistry Kinds = KindCatalog.Create( );

    private static readonly AssetId Picture = new( new string( 'c', 64 ) );

    private static readonly Board Cork = new( new( "cork" ), "Cork", new( new( 200, 160, 100 ), new( PaperKind.IsometricDots, 24 ) ), null,
        new( new( 20, 20, 20 ), false ), Pinned: true );

    private static readonly Board Slate = new( new( "slate" ), "Slate", new( new( 40, 50, 60 ), new( PaperKind.Lines, 32 ) ), null, BoardPen.Contrast, false );

    private static readonly string Fixture = Path.Combine( AppContext.BaseDirectory, "Fixtures", "Sessions", "schema-2-boards.json" );

    /// <summary>While schema 2 is the one written, the file is exactly what the codec writes for the session it was made from.</summary>
    [Fact]
    public void TheFixtureIsWhatSchemaTwoWrites( )
    {
        var bytes = SessionCodec.Encode( Boards( ), 5, "Fixture.assets", DateTimeOffset.UnixEpoch );
        if ( Environment.GetEnvironmentVariable( "WAYSCRIBER_FIXTURE_OUTPUT" ) is { } output )
        {
            Directory.CreateDirectory( output );
            File.WriteAllBytes( Path.Combine( output, "schema-2-boards.json" ), bytes );

            return;
        }

        Assert.Equal( File.ReadAllBytes( Fixture ), bytes );
    }

    /// <summary>Everything boards add reads back as it was written.</summary>
    [Fact]
    public void BoardsPagesBinsOffsetsAndHistoriesReadBackAsWritten( )
    {
        var original = Boards( );

        var loaded = SessionCodec.Decode( File.ReadAllBytes( Fixture ) );

        Assert.True( loaded.Success, loaded.Error?.ToString( ) );
        Assert.Empty( loaded.HistoryWarnings );
        var session = loaded.Value!.Session;
        var document = session.Document;
        Assert.Equal( original.Document.Boards, document.Boards );
        Assert.Equal( original.Document.ActiveScene, document.ActiveScene );
        Assert.Equal( original.Document.Scenes.Length, document.Scenes.Length );
        Assert.All( original.Document.Scenes.Zip( document.Scenes ), pair => Assert.True( SceneEquality.Equivalent( pair.First, pair.Second, Kinds ) ) );
        Assert.Equal( original.Document.Scenes.Select( page => page.Board ), document.Scenes.Select( page => page.Board ) );
        Assert.Equal( original.PageOffsets, session.PageOffsets );

        var bin = Assert.Single( document.DeletedBoards );
        Assert.Equal( (Slate with { ActivePage = bin.Pages[0].Id }, 3), (bin.Board, bin.OriginalIndex) );
        Assert.Equal( ["Kept"], bin.Pages.Select( page => page.Name ) );
        Assert.Equal( ["Draw"], session
            .Histories[bin.Pages[0].Id]
            .Undo.Select( step => step.Label ) );

        Assert.Equal( "Deleted", Assert.Single( document.DeletedScenes )
            .Scene.Name );

        var corkPage = document
            .PagesOf( Cork.Id )
            .Single( );

        var steps = session.Histories[corkPage.Id].Undo;
        Assert.Equal( ["Draw", "Background"], steps.Select( step => step.Label ) );
        Assert.All( steps, step => Assert.Equal( (Cork.Id, Cork.Id), (step.Before.Board, step.After.Board) ) );
        Assert.Equal( Underlaid( ), steps[1].After.Background );
        Assert.Null( Assert.IsType<ImageBackground>( document
                .PagesOf( BoardId.Whiteboard )
                .Single( )
                .Background )
            .Underlay );
    }

    /// <summary>A history step that puts its page on another board than the page's own, before or after, ends that page's history there.</summary>
    [Theory]
    [InlineData( "before" )]
    [InlineData( "after" )]
    public void AHistoryStepOnAnotherBoardEndsThePagesHistory( string side )
    {
        var file = JsonNode.Parse( File.ReadAllBytes( Fixture ) )!;
        var corkPage = file["document"]!["scenes"]!
            .AsArray( )
            .Single( page => page!["board"]!.GetValue<string>( ) == "cork" )!;

        var undo = file["history"]!["scenes"]![corkPage["id"]!.GetValue<string>( )]!["undo"]!.AsArray( );
        var change = undo[^1]!["changes"]!
            .AsArray( )
            .Single( item => item!["op"]!.GetValue<string>( ) == "page" )!;

        change[side]!["board"] = "whiteboard";

        var loaded = SessionCodec.Decode( System.Text.Encoding.UTF8.GetBytes( file.ToJsonString( ) ) );

        Assert.True( loaded.Success, loaded.Error?.ToString( ) );
        var page = new SceneId( new( corkPage["id"]!.GetValue<string>( ) ) );
        Assert.Empty( loaded.Value!.Session.Histories[page].Undo );
        Assert.Contains( loaded.HistoryWarnings, warning => warning.Reason == "History truncated at invalid step" );
    }

    /// <summary>A session that breaks a board rule does not open, and one with a page offset for a page it does not keep neither.</summary>
    [Theory]
    [InlineData( "board" )]
    [InlineData( "offset" )]
    [InlineData( "active" )]
    public void ASessionThatBreaksABoardRuleIsRefused( string breach )
    {
        var file = JsonNode.Parse( File.ReadAllBytes( Fixture ) )!;
        switch ( breach )
        {
            case "board":
                file["document"]!["scenes"]![0]!["board"] = "nowhere";

                break;
            case "offset":
                file["pageOffsets"]![Guid
                    .CreateVersion7( )
                    .ToString( )] = new JsonObject { ["x"] = 1, ["y"] = 2 };

                break;
            default:
                file["document"]!["boards"]![0]!["activePage"] = null;

                break;
        }

        Assert.Equal( LoadError.InvalidDocument, SessionCodec.Decode( System.Text.Encoding.UTF8.GetBytes( file.ToJsonString( ) ) )
            .Error );
    }

    /// <summary>
    /// The session the fixture was written from, with fixed ids and times: the built-in boards and two of its own, one pinned with its own pen
    /// and paper; a picture page on Whiteboard over the board's colour; a page given a picture over a colour of its own in its history; a
    /// deleted page; a deleted board with its page and history; and where two pages were moved to.
    /// </summary>
    private static Session Boards( )
    {
        var tools = ToolSettings.Create( );

        Shape Box( int n ) => new RectangleShape
        {
            Id = new( Id( 100 + n ) ),
            Style = tools.StyleFor( Tool.Pen ),
            Placement = new( new( 40 * n, 120 ), 0 ),
            Size = new( 80, 40 )
        };

        Scene Page( int n, BoardId board, string name, Background? background = null ) => new( new( Id( n ) ), board, name,
            background ?? new InheritBackground( ), [], 1, 1 );

        ImmutableArray<Scene> pages =
        [
            Page( 1, BoardId.Overlay, "Scene 1" ),
            Page( 2, BoardId.Whiteboard, "Plan", new ImageBackground( Picture ) { Frame = new( 0, 0, 160, 100 ) } ),
            Page( 3, Cork.Id, "Notes" )
        ];

        var kept = Page( 6, Slate.Id, "Kept" );
        var deletedBoard = new DeletedBoard( Slate with { ActivePage = kept.Id }, 3, [kept], DateTimeOffset.UnixEpoch );
        var boards = BoardTemplates
            .BuiltIns.Add( Cork )
            .Select( board => board with
            {
                ActivePage = pages.FirstOrDefault( page => page.Board == board.Id )
                    ?.Id
            } );

        var document = new Document( [.. boards], pages, pages[2].Id, [new( Page( 5, BoardId.Overlay, "Deleted" ), 1, DateTimeOffset.UnixEpoch )],
            [deletedBoard], ImmutableDictionary<AssetId, AssetInfo>.Empty.Add( Picture, new( Picture, "image/png", 160, 100, 1234 ) ) );

        var histories = document
            .AllScenes( )
            .ToImmutableDictionary( page => page.Id, _ => SceneHistory.Empty );

        var session = new Session( document, histories, tools, [new( 255, 0, 0 )], new( Id( 900 ), "Fixture", DateTimeOffset.UnixEpoch ) )
        {
            PageOffsets = ImmutableDictionary<SceneId, Vector2>
                .Empty.Add( pages[2].Id, new( 120, -40 ) )
                .Add( kept.Id, new( -8, 16 ) )
        };

        var notes = pages[2] with { Shapes = [Box( 3 )] };
        session = HistoryEdits.Commit( session, notes.Id, notes, "Draw", Kinds ).Value;

        session = HistoryEdits.Commit( session, notes.Id, notes with { Background = Underlaid( ) }, "Background", Kinds ).Value;

        return session with
        {
            Histories = session.Histories.SetItem( kept.Id, new( [new( "Draw", kept, kept with { Shapes = [Box( 6 )] } )], [] ) ),
            Document = session.Document with { DeletedBoards = [deletedBoard with { Pages = [kept with { Shapes = [Box( 6 )] }] }] }
        };
    }

    /// <summary>The picture over a colour of its own, as the history gives it to Notes.</summary>
    private static ImageBackground Underlaid( ) => new( Picture ) { Frame = new( 0, 0, 160, 100 ), Underlay = new( 9, 9, 9 ) };

    private static Guid Id( int n ) => new( $"00000000-0000-7000-8000-{n:D12}" );
}
