using System.Collections.Immutable;
using System.Globalization;
using SharpMarker.Domain;

namespace SharpMarker.TestSupport;

/// <summary>Documents and sessions built by hand for tests, arranged the way boards require.</summary>
public static class BoardPages
{
    /// <summary>
    /// The session with <paramref name="pages"/> in place of its pages, arranged as boards require: a picture page on Overlay, which stands
    /// over the live desktop, moves to Whiteboard with its history; Overlay gets an empty page when it has none; each board opens on its first
    /// page; <paramref name="active"/>, or else the first page, is shown; and every page has a history.
    /// </summary>
    public static Session WithPages( this Session session, IEnumerable<Scene> pages, SceneId? active = null )
    {
        var moved = new HashSet<SceneId>( );
        var arranged = new List<Scene>( );
        foreach ( var page in pages )
        {
            var picture = page.Board == BoardId.Overlay && !DocumentEdits.Overlaid( page.Background );
            if ( picture )
            {
                moved.Add( page.Id );
            }

            arranged.Add( picture ? page with { Board = BoardId.Whiteboard } : page );
        }

        if ( !arranged.Any( page => page.Board == BoardId.Overlay ) )
        {
            arranged.Add( Scene.Create( "Desktop" ) );
        }

        var boards = session.Document.Boards.Select( board => board with
        {
            ActivePage = arranged.FirstOrDefault( page => page.Board == board.Id )
                ?.Id
        } );

        var document = (session.Document with { Boards = [.. boards], Scenes = [.. arranged] }).Activate( active ?? arranged[0].Id );
        var histories = session.Histories;
        foreach ( var page in arranged )
        {
            var history = histories.GetValueOrDefault( page.Id, SceneHistory.Empty );
            histories = histories.SetItem( page.Id, moved.Contains( page.Id ) ? OnBoard( history, BoardId.Whiteboard ) : history );
        }

        return session with { Document = document, Histories = histories };
    }

    /// <summary>
    /// The session with <paramref name="page"/> shown on a board of <paramref name="color"/> on plain paper, as <see cref="WithSolidBoard"/>
    /// finds or adds it, with its history: in place of the session's page with its id, or after its pages. The other pages stay, arranged
    /// as <see cref="WithPages"/> arranges pages.
    /// </summary>
    public static Session WithPageOnSolidBoard( this Session session, Scene page, Rgba color )
    {
        var (document, board) = session.Document.WithSolidBoard( color );
        var pages = Replaced( document.Scenes, page with { Board = board } );
        var history = OnBoard( session.Histories.GetValueOrDefault( page.Id, SceneHistory.Empty ), board );
        var moved = session with { Document = document, Histories = session.Histories.SetItem( page.Id, history ) };

        return moved.WithPages( pages, page.Id );
    }

    /// <summary>
    /// The document with a board of <paramref name="color"/> on plain paper, and that board: one of its own that looks so already, such as
    /// Whiteboard or Blackboard, or else one added after its boards, which keeps the user's pen.
    /// </summary>
    public static (Document Document, BoardId Board) WithSolidBoard( this Document document, Rgba color )
    {
        var look = BoardLook.Solid( color );
        foreach ( var board in document.Boards )
        {
            if ( board.Look == look )
            {
                return (document, board.Id);
            }
        }

        var id = new BoardId( string.Create( CultureInfo.InvariantCulture, $"{LocalNames.SolidBoard}{color.R:x2}{color.G:x2}{color.B:x2}{color.A:x2}" ) );
        var added = new Board( id, $"{LocalNames.SolidBoardName}{color.ToHex( )}", look, null, BoardPen.Keep, false );

        return (document with { Boards = document.Boards.Add( added ) }, id);
    }

    /// <summary>
    /// The session with a small PNG among its images, and a background that shows it whole, 10 by 10 at the origin, over a clear underlay: a
    /// change of background that any page, one on Overlay too, can take as an edit that can be undone.
    /// </summary>
    public static (Session Session, ImageBackground Picture) WithPicture( this Session session )
    {
        var asset = LargeSessions.Asset( LocalNames.PictureAsset );
        var document = session.Document with { Assets = session.Document.Assets.SetItem( asset.Id, asset ) };
        var picture = new ImageBackground( asset.Id ) { Frame = new( 0, 0, asset.Width, asset.Height ), Underlay = new( 0, 0, 0, 0 ) };

        return (session with { Document = document }, picture);
    }

    /// <summary><paramref name="pages"/> with <paramref name="page"/> in place of the one with its id, or after them all when none has it.</summary>
    private static ImmutableArray<Scene> Replaced( ImmutableArray<Scene> pages, Scene page )
    {
        for ( var index = 0; index < pages.Length; index++ )
        {
            if ( pages[index].Id == page.Id )
            {
                return pages.SetItem( index, page );
            }
        }

        return pages.Add( page );
    }

    /// <summary>A page's history with every snapshot on <paramref name="board"/>, as the page keeps it when it moves there.</summary>
    private static SceneHistory OnBoard( SceneHistory history, BoardId board )
    {
        Scene Moved( Scene snapshot ) => snapshot with { Board = board };

        ImmutableArray<HistoryStep> Steps( ImmutableArray<HistoryStep> steps ) =>
            [.. steps.Select( step => step with { Before = Moved( step.Before ), After = Moved( step.After ) } )];

        return new( Steps( history.Undo ), Steps( history.Redo ) );
    }
}

file static class LocalNames
{
    internal const string SolidBoard = "solid-";

    internal const string SolidBoardName = "Solid ";

    /// <summary>The picture's index among the PNGs <see cref="LargeSessions.Asset"/> names, past those its sessions hold.</summary>
    internal const int PictureAsset = 0xC0FFEE;
}
