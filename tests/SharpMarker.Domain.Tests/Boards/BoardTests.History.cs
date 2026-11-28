using System.Collections.Immutable;
using SharpMarker.Domain.Kinds;

namespace SharpMarker.Domain.Tests;

public sealed partial class BoardTests
{
    /// <summary>An edit cannot move a page to another board: only a move does, with the page's whole history.</summary>
    [Fact]
    public void ACommitThatChangesThePagesBoardIsRefused( )
    {
        var session = Session.Create( );
        var page = session.Document.Active;

        var moved = HistoryEdits.Commit( session, page.Id, page with { Board = BoardId.Whiteboard }, "Move", Kinds );

        Assert.Equal( EditRefusal.InvalidValue, moved.Refusal );
    }

    /// <summary>A picture page goes on the shown board, after the shown page; shown on the live desktop, it goes on Whiteboard instead.</summary>
    [Fact]
    public void AnImportedPictureGoesOnTheShownBoardButNeverOnTheLiveDesktop( )
    {
        var asset = new AssetInfo( new( new string( 'b', 64 ) ), "image/png", 10, 10, 100 );

        var fromDesktop = ImageSceneEdits.Import( Session.Create( ), asset, "Picture", Kinds ).Value.Document;

        var onBoard = BoardEdits.Switch( Session.Create( ), BoardId.Blackboard ).Value;

        var fromBoard = ImageSceneEdits.Import( onBoard, asset, "Picture", Kinds ).Value.Document;

        Assert.Equal( BoardId.Whiteboard, fromDesktop.Active.Board );
        Assert.Null( (( ImageBackground ) fromDesktop.Active.Background).Underlay );
        Assert.Equal( BoardId.Blackboard, fromBoard.Active.Board );
        Assert.Equal( [onBoard.Document.ActiveScene, fromBoard.ActiveScene], fromBoard
            .PagesOf( BoardId.Blackboard )
            .Select( page => page.Id ) );

        Assert.Empty( DocumentValidator.Validate( fromDesktop, Kinds ) );
        Assert.Empty( DocumentValidator.Validate( fromBoard, Kinds ) );
    }

    [Fact]
    public void APageShowsItsBoardUnlessItKeepsAnOverrideOrIsAPicture( )
    {
        var blue = BoardLook.Solid( new( 10, 20, 200 ) );
        var picture = new ImageBackground( new( new string( 'c', 64 ) ) ) { Frame = new( 0, 0, 10, 10 ) };

        Assert.Equal( new Backdrop( new( 10, 20, 200 ), null ), Backdrop.Of( blue, new InheritBackground( ) ) );
        Assert.Same( Backdrop.Live, Backdrop.Of( BoardLook.Transparent, new InheritBackground( ) ) );
        Assert.Same( Backdrop.Live, Backdrop.Of( blue, new TransparentBackground( ) ) );
        Assert.Equal( new Backdrop( new( 1, 2, 3 ), null ), Backdrop.Of( blue, new BoardBackground( new( 1, 2, 3 ) ) ) );
        Assert.Equal( new Backdrop( new( 10, 20, 200 ), picture ), Backdrop.Of( blue, picture ) );
        Assert.Equal( new Backdrop( new( 4, 5, 6 ), picture with { Underlay = new( 4, 5, 6 ) } ),
            Backdrop.Of( blue, picture with { Underlay = new( 4, 5, 6 ) } ) );
    }

    /// <summary>A board's pen: its own colour, else a contrasting one when it contrasts, and none on the live desktop or when it keeps the user's.</summary>
    [Fact]
    public void ABoardsPenIsItsOwnColourOrOneThatContrasts( )
    {
        var white = BoardLook.Solid( new( 248, 249, 252 ) );
        var slate = BoardLook.Solid( new( 40, 46, 56 ) );

        Assert.Equal( DrawingColors.Named( "black" ), BoardPen.Contrast.For( white ) );
        Assert.Equal( DrawingColors.Named( "white" ), BoardPen.Contrast.For( slate ) );
        Assert.Equal( new Rgba( 1, 2, 3 ), new BoardPen( new( 1, 2, 3 ), true ).For( slate ) );
        Assert.Null( BoardPen.Keep.For( white ) );
        Assert.Null( BoardPen.Contrast.For( BoardLook.Transparent ) );
        Assert.Null( new BoardPen( new( 1, 2, 3 ), false ).For( BoardLook.Transparent ) );
    }

    /// <summary>
    /// A board's paper shows on its pages, and under a picture that takes the board's colour; a picture with an underlay of its own, a colour
    /// kept from before boards and the live desktop show none.
    /// </summary>
    [Fact]
    public void APageShowsItsBoardsPaperWhereItShowsTheBoardsColour( )
    {
        var grid = new Paper( PaperKind.Grid, 24 );
        var look = BoardLook.Solid( new( 250, 250, 245 ) ) with { Paper = grid };
        var picture = new ImageBackground( new( new string( 'c', 64 ) ) ) { Frame = new( 0, 0, 10, 10 ) };

        Assert.Same( grid, Backdrop.Of( look, new InheritBackground( ) )
            .Paper );

        Assert.Same( grid, Backdrop.Of( look, picture )
            .Paper );

        Assert.Same( Paper.Plain, Backdrop.Of( look, picture with { Underlay = new( 4, 5, 6 ) } )
            .Paper );

        Assert.Same( Paper.Plain, Backdrop.Of( look, new BoardBackground( new( 1, 2, 3 ) ) )
            .Paper );

        Assert.Same( Backdrop.Live, Backdrop.Of( BoardLook.Transparent with { Paper = grid }, new InheritBackground( ) ) );
        Assert.NotEqual( Backdrop.Of( BoardLook.Solid( new( 250, 250, 245 ) ), new InheritBackground( ) ), Backdrop.Of( look, new InheritBackground( ) ) );
    }

    /// <summary>Each rule a document with boards keeps refuses the document that breaks it.</summary>
    [Theory]
    [MemberData( nameof( Breaches ) )]
    public void EveryBoardRuleRefusesTheDocumentThatBreaksIt( string breach )
    {
        var document = BoardEdits.Switch( Session.Create( ), BoardId.Whiteboard ).Value.Document;

        var overlay = document
            .PagesOf( BoardId.Overlay )
            .Single( );

        var white = document.Active;

        Board Board( BoardId id ) => document.FindBoard( id )!;

        Document Replace( Board board ) => document with { Boards = document.Boards.Replace( Board( board.Id ), board ) };

        var broken = breach switch
        {
            "no overlay" => document with { Boards = document.Boards.RemoveAt( 0 ), Scenes = [white] },
            "transparent overlay" => Replace( Board( BoardId.Overlay ) with { Look = BoardLook.Solid( new( 1, 1, 1 ) ) } ),
            "orphan page" => document with { Scenes = document.Scenes.Add( Scene.Create( "Lost", board: new( "lost" ) ) ) },
            "picture on overlay" => document with
            {
                Scenes = document.Scenes.Replace( overlay, overlay with { Background = new ImageBackground( new( new string( 'd', 64 ) ) ) } )
            },
            "duplicate board" => document with { Boards = document.Boards.Add( Board( BoardId.Blackboard ) ) },
            "bad slug" => document with { Boards = document.Boards.Add( Board( BoardId.Blackboard ) with { Id = new( "Not a slug" ) } ) },
            "stale active page" => Replace( Board( BoardId.Whiteboard ) with { ActivePage = overlay.Id } ),
            "empty board with a page" => Replace( Board( BoardId.Overlay ) with { ActivePage = null } ),
            "overlay without pages" => document with { Scenes = [white] },
            "deleted board page elsewhere" => document with
            {
                DeletedBoards = [new( Board( BoardId.Blackboard ) with { Id = new( "cork" ) }, 3, [Scene.Create( "Elsewhere" )], DateTimeOffset.UnixEpoch )]
            },
            "bad paper" => Replace( Board( BoardId.Whiteboard ) with { Look = new( BoardColors.Whiteboard, new( PaperKind.Grid, 4 ) ) } ),
            _ => document with
            {
                Boards =
                [
                    .. document.Boards, .. Enumerable
                        .Range( 1, DocumentValidator.BoardLimit )
                        .Select( n => Board( BoardId.Blackboard ) with { Id = new( "board-" + n ) } )
                ]
            }
        };

        Assert.NotEmpty( DocumentValidator.Validate( broken, Kinds ) );
    }

    /// <summary>The shown page is always its board's active page.</summary>
    [Fact]
    public void TheShownPageMustBeItsBoardsActivePage( )
    {
        var session = DocumentEdits.Create( Session.Create( ) ).Value;

        var stale = session.Document with { ActiveScene = session.Document.Scenes[0].Id };

        Assert.Contains( DocumentValidator.Validate( stale, Kinds ), error => error.Code == ValidationCode.InvalidActivePage );
        Assert.Empty( DocumentValidator.Validate( stale.Activate( stale.ActiveScene ), Kinds ) );
    }

    /// <summary>A page's offset belongs to a page the document keeps, and stays within reach.</summary>
    [Fact]
    public void PageOffsetsMustBeOfKeptPagesAndWithinReach( )
    {
        var session = Session.Create( );
        var page = session.Document.ActiveScene;

        Assert.Empty( DocumentValidator.ValidateSession( session with { PageOffsets = Offset( page, new( 120, -40 ) ) }, Kinds ) );
        Assert.NotEmpty( DocumentValidator.ValidateSession( session with { PageOffsets = Offset( SceneId.New( ), default ) }, Kinds ) );
        Assert.NotEmpty( DocumentValidator.ValidateSession( session with { PageOffsets = Offset( page, new( 2_000_000, 0 ) ) }, Kinds ) );
    }

    private static ImmutableDictionary<SceneId, Vector2> Offset( SceneId page, Vector2 offset ) =>
        ImmutableDictionary<SceneId, Vector2>.Empty.Add( page, offset );
}
