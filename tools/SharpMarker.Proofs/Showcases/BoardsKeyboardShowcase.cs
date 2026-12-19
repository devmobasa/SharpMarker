using System.Text.Json.Nodes;

namespace SharpMarker.Proofs.Showcases;

/// <summary>
/// The keyboard in Boards and pages: Tab moves between the boards and the page cards, Enter on a board goes on to its pages, Enter on a page
/// opens it and closes the panel, and Shift+Enter shows a board while the panel stays open.
/// </summary>
internal sealed class BoardsKeyboardShowcase( Showcase scene, OwnedOverlay overlay )
{
    internal static readonly Proof Proof = Showcase.Make( ProtocolNames.BoardsKeyboard, demo => new BoardsKeyboardShowcase( demo, demo.Overlay ).Run( ) );

    internal async Task Run( )
    {
        await WriteBoards( )
            .ConfigureAwait( false );

        scene.Begin( "" );
        await scene
            .Pause( LocalNames.LeadMs )
            .ConfigureAwait( false );

        await OpenPanel( )
            .ConfigureAwait( false );

        await ChooseWhiteboard( )
            .ConfigureAwait( false );

        await GoOnToPages( )
            .ConfigureAwait( false );

        await OpenSecondPage( )
            .ConfigureAwait( false );

        await KeepPanelOpen( )
            .ConfigureAwait( false );

        await ClosePanel( )
            .ConfigureAwait( false );
    }

    /// <summary>Before the recording: a blackboard page, which is shown, and three whiteboard pages, back on the first.</summary>
    private async Task WriteBoards( )
    {
        await WritePage( LocalNames.IdeasTitle, [(200, 430, 480, 430)] )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.W, LocalNames.Ctrl )
            .ConfigureAwait( false );

        await WritePage( LocalNames.KickoffTitle, [(110, 400, 520, 400)] )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.N, LocalNames.Ctrl, LocalNames.Alt )
            .ConfigureAwait( false );

        await WritePage( LocalNames.SketchTitle, [(300, 620, 500, 420), (500, 420, 700, 620), (700, 620, 300, 620)] )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.N, LocalNames.Ctrl, LocalNames.Alt )
            .ConfigureAwait( false );

        await WritePage( LocalNames.NextStepsTitle, [(130, 430, 170, 470), (170, 470, 240, 390), (130, 540, 170, 580), (170, 580, 240, 500)] )
            .ConfigureAwait( false );

        for ( var page = 0; page < 2; page++ )
        {
            await overlay
                .Chord( LocalNames.LeftKey, LocalNames.Ctrl, LocalNames.Alt )
                .ConfigureAwait( false );
        }

        await overlay
            .Chord( PropertyNames.B, LocalNames.Ctrl )
            .ConfigureAwait( false );

        await scene
            .Move( LocalNames.RestX, LocalNames.RestY, 200 )
            .ConfigureAwait( false );

        await scene
            .Until( snapshot => IsShowing( snapshot, TokenNames.Blackboard, LocalNames.IdeasTitle ), "The blackboard page shown" )
            .ConfigureAwait( false );
    }

    /// <summary>A title, then a few pen strokes under it, so the page's card is easy to tell apart.</summary>
    private async Task WritePage( string title, (int X, int Y, int EndX, int EndY)[] strokes )
    {
        await scene
            .Text( title, 110, 300 )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.F )
            .ConfigureAwait( false );

        foreach ( var (x, y, endX, endY) in strokes )
        {
            await scene
                .Move( x, y, 150 )
                .ConfigureAwait( false );

            await overlay
                .Point( LocalNames.PointerDown )
                .ConfigureAwait( false );

            await scene
                .Move( endX, endY, 250 )
                .ConfigureAwait( false );

            await overlay
                .Point( LocalNames.PointerUp )
                .ConfigureAwait( false );
        }
    }

    private async Task OpenPanel( )
    {
        await overlay
            .Chord( PropertyNames.B, LocalNames.Ctrl, LocalNames.Shift )
            .ConfigureAwait( false );

        await scene
            .Until( snapshot => FooterContains( snapshot, LocalNames.PagesFooter ), "The panel open with the pages focused" )
            .ConfigureAwait( false );

        await scene
            .Pause( LocalNames.MotionMs )
            .ConfigureAwait( false );

        scene.Caption( "Ctrl+Shift+B  /  Opens Boards and pages" );
        await scene
            .Pause( 1300 )
            .ConfigureAwait( false );
    }

    /// <summary>Tab to the boards, then the arrows up or down the list to the Whiteboard.</summary>
    private async Task ChooseWhiteboard( )
    {
        scene.Caption( "" );
        await overlay
            .Press( LocalNames.Tab )
            .ConfigureAwait( false );

        var boards = await scene
            .Until( IsOnBoards, "Tab moving the focus to the boards" )
            .ConfigureAwait( false );

        scene.Caption( "Tab  ·  ↑↓  /  Over to the boards, then choose one" );
        await scene
            .Pause( 700 )
            .ConfigureAwait( false );

        var steps = BoardsToWhiteboard( boards );
        var key = steps < 0 ? LocalNames.UpKey : PropertyNames.Down;
        for ( var step = 0; step < Math.Abs( steps ); step++ )
        {
            await overlay
                .Press( key )
                .ConfigureAwait( false );

            await scene
                .Pause( LocalNames.StepMs )
                .ConfigureAwait( false );
        }

        await scene
            .Until( snapshot => FocusedBoard( snapshot ) == LocalNames.Whiteboard, "The Whiteboard focused" )
            .ConfigureAwait( false );

        await scene
            .Pause( 600 )
            .ConfigureAwait( false );
    }

    private async Task GoOnToPages( )
    {
        scene.Caption( "" );
        await overlay
            .Press( PropertyNames.Return )
            .ConfigureAwait( false );

        await scene
            .Until( snapshot => FooterContains( snapshot, LocalNames.PagesFooter ) && IsCardFocused( snapshot, LocalNames.FirstCard ),
                "Enter going on to the Whiteboard's first page" )
            .ConfigureAwait( false );

        scene.Caption( "Enter  /  Goes on to the board's pages" );
        await scene
            .Pause( 1500 )
            .ConfigureAwait( false );
    }

    private async Task OpenSecondPage( )
    {
        scene.Caption( "" );
        await overlay
            .Press( LocalNames.RightKey )
            .ConfigureAwait( false );

        await scene
            .Until( snapshot => IsCardFocused( snapshot, LocalNames.SecondCard ), "The second page focused" )
            .ConfigureAwait( false );

        await scene
            .Pause( LocalNames.StepMs )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.Return )
            .ConfigureAwait( false );

        await scene
            .Until( snapshot => IsClosed( snapshot ) && IsShowing( snapshot, TokenNames.Whiteboard, LocalNames.SketchTitle ),
                "Enter opening the page and closing the panel" )
            .ConfigureAwait( false );

        scene.Caption( "Enter  /  Opens the page and closes the panel" );
        await scene
            .Pause( 1700 )
            .ConfigureAwait( false );
    }

    /// <summary>Opens the panel again, on the page shown, and shows the blackboard with Shift+Enter while the panel stays open.</summary>
    private async Task KeepPanelOpen( )
    {
        scene.Caption( "" );
        await overlay
            .Chord( PropertyNames.B, LocalNames.Ctrl, LocalNames.Shift )
            .ConfigureAwait( false );

        await scene
            .Until( snapshot => IsCardFocused( snapshot, LocalNames.SecondCard ), "The panel open again on the page shown" )
            .ConfigureAwait( false );

        await scene
            .Pause( LocalNames.MotionMs )
            .ConfigureAwait( false );

        await overlay
            .Press( LocalNames.Tab )
            .ConfigureAwait( false );

        await scene
            .Until( snapshot => IsOnBoards( snapshot ) && FocusedBoard( snapshot ) == LocalNames.Whiteboard, "Tab back to the Whiteboard" )
            .ConfigureAwait( false );

        await scene
            .Pause( LocalNames.StepMs )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.Down )
            .ConfigureAwait( false );

        await scene
            .Until( snapshot => FocusedBoard( snapshot ) == LocalNames.Blackboard, "The Blackboard focused" )
            .ConfigureAwait( false );

        await scene
            .Pause( LocalNames.StepMs )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.Return, LocalNames.Shift )
            .ConfigureAwait( false );

        await scene
            .Until( snapshot => !IsClosed( snapshot ) && IsShowing( snapshot, TokenNames.Blackboard, LocalNames.IdeasTitle ),
                "Shift+Enter showing the blackboard behind the open panel" )
            .ConfigureAwait( false );

        scene.Caption( "Shift+Enter  /  Shows the board and keeps the panel open" );
        await scene
            .Pause( 1600 )
            .ConfigureAwait( false );
    }

    private async Task ClosePanel( )
    {
        scene.Caption( "" );
        await overlay
            .Press( LocalNames.Escape )
            .ConfigureAwait( false );

        await scene
            .Until( IsClosed, "Esc closing the panel" )
            .ConfigureAwait( false );

        await scene
            .Pause( LocalNames.MotionMs )
            .ConfigureAwait( false );

        scene.Caption( "Esc  /  Closes the panel" );
        await scene
            .Pause( 1200 )
            .ConfigureAwait( false );
    }

    /// <summary>How many rows the Whiteboard is below the focused board; negative when it is above.</summary>
    private static int BoardsToWhiteboard( AppSnapshot snapshot )
    {
        var rows = OrderByTop( snapshot.Nodes( LocalNames.Board ) );
        var focused = FocusedBoard( snapshot );
        var from = Array.FindIndex( rows, node => Label( node ) == focused );
        var to = Array.FindIndex( rows, node => Label( node ) == LocalNames.Whiteboard );
        Proof.Require( from >= 0 && to >= 0, "The boards list shows the focused board and the Whiteboard." );

        return to - from;
    }

    private static JsonObject[] OrderByTop( IEnumerable<JsonObject> nodes ) => [.. nodes.OrderBy( node => Bound( node, LocalNames.TopBound ) )];

    private static string? FocusedBoard( AppSnapshot snapshot ) => Focused( snapshot, LocalNames.BoardMore, LocalNames.Board, IsBeside );

    private static string? FocusedCard( AppSnapshot snapshot ) => Focused( snapshot, LocalNames.CardMore, LocalNames.Card, IsInside );

    /// <summary>
    /// The label of the board or card that has the focus: the one that shows its ⋯ button while the pointer is away. A board's button is
    /// beside its row, a card's is on the card.
    /// </summary>
    private static string? Focused( AppSnapshot snapshot, string moreKey, string itemKey, Func<JsonObject, double, double, bool> holds )
    {
        var more = snapshot
            .Nodes( moreKey )
            .FirstOrDefault( );

        if ( more is null )
        {
            return null;
        }

        var (x, y) = OwnedOverlay.Center( more );
        var item = snapshot
            .Nodes( itemKey )
            .FirstOrDefault( node => holds( node, x, y ) );

        return item is null ? null : Label( item );
    }

    private static bool IsOnBoards( AppSnapshot snapshot ) =>
        FooterContains( snapshot, LocalNames.BoardsFooter ) && FocusedBoard( snapshot ) is not null;

    private static bool IsCardFocused( AppSnapshot snapshot, string prefix ) =>
        FocusedCard( snapshot )?.StartsWith( prefix, StringComparison.Ordinal ) == true;

    private static bool IsBeside( JsonObject node, double x, double y ) =>
        y >= Bound( node, LocalNames.TopBound ) && y <= Bound( node, LocalNames.BottomBound );

    private static bool IsInside( JsonObject node, double x, double y ) =>
        x >= Bound( node, LocalNames.LeftBound ) && x <= Bound( node, LocalNames.RightBound ) &&
        y >= Bound( node, LocalNames.TopBound ) && y <= Bound( node, LocalNames.BottomBound );

    private static bool FooterContains( AppSnapshot snapshot, string text ) => snapshot
        .Nodes( LocalNames.Footer )
        .Any( node => Label( node )
            .Contains( text, StringComparison.Ordinal ) );

    private static bool IsClosed( AppSnapshot snapshot ) => !snapshot
        .Nodes( PropertyNames.BoardsPanel )
        .Any( );

    /// <summary>The shown page is on <paramref name="board"/> and holds the text <paramref name="title"/>.</summary>
    private static bool IsShowing( AppSnapshot snapshot, string board, string title ) =>
        snapshot.ActiveScene[PropertyNames.Board]?.GetValue<string>( ) == board &&
        snapshot.Shapes.Any( shape => shape[LocalNames.ShapeText]?.GetValue<string>( ) == title );

    private static double Bound( JsonObject node, string side ) => node[side]!.GetValue<double>( );

    private static string Label( JsonObject node ) => node[PropertyNames.Label]?.GetValue<string>( ) ?? "";
}

file static class LocalNames
{
    internal const string Board = "boards:board";

    internal const string BoardMore = "boards:board-more";

    internal const string Card = "boards:card";

    internal const string CardMore = "boards:card-more";

    internal const string Footer = "boards:footer";

    internal const string PagesFooter = "Tab Boards";

    internal const string BoardsFooter = "Tab Pages";

    internal const string Whiteboard = "Whiteboard";

    internal const string Blackboard = "Blackboard";

    internal const string FirstCard = "1. ";

    internal const string SecondCard = "2. ";

    internal const string KickoffTitle = "1   Kickoff";

    internal const string SketchTitle = "2   Sketch";

    internal const string NextStepsTitle = "3   Next steps";

    internal const string IdeasTitle = "Ideas";

    internal const string Ctrl = "ctrl";

    internal const string Alt = "alt";

    internal const string Shift = "shift";

    internal const string Tab = "Tab";

    internal const string UpKey = "Up";

    internal const string LeftKey = "Left";

    internal const string RightKey = "Right";

    internal const string Escape = "Escape";

    internal const string PointerDown = "down";

    internal const string PointerUp = "up";

    internal const string ShapeText = "text";

    internal const string LeftBound = "Left";

    internal const string RightBound = "Right";

    internal const string TopBound = "Top";

    internal const string BottomBound = "Bottom";

    internal const int RestX = 1250;

    internal const int RestY = 780;

    internal const int LeadMs = 600;

    internal const int MotionMs = 500;

    internal const int StepMs = 450;
}
