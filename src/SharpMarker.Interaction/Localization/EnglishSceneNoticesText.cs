namespace SharpMarker.Interaction.Localization;

public sealed partial class EnglishSceneNoticesText : SceneNoticesText
{
    public EnglishSceneNoticesText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        _unpin = transform( "Unpinned {0}" );
        _pin = transform( "Pinned {0}" );
        _noBoard = transform( "No board {0}" );
        _boardDeleted = transform( "Board deleted: {0}" );
        _restored = transform( "Restored {0}" );
        _boardDuplicated = transform( "Board duplicated: {0}" );
        _pageDeleted = transform( "Page deleted: {0}" );
        _movedTo = transform( "Moved {0} to {1}" );
        _copiedTo = transform( "Copied {0} to {1}" );
        _noBoardShowingTheLiveDesktop = transform( "No board {0}; showing the live desktop" );
        CanvasPositionReset = transform( "Canvas position reset" );
        NoRecentBoard = transform( "No recent board" );
        NoOtherBoardOpens = transform( "No other board opens" );
        ThatChangeCouldNotBeMade = transform( "That change could not be made" );
        NameThePageEnterSavesEscapeCancels = transform( "Name the page; Enter saves, Escape cancels." );
        EnterANameEnterSavesEscapeCancels = transform( "Enter a name; Enter saves, Escape cancels." );
        SceneChanged = transform( "Scene changed" );
        NameTheBoardEnterSavesEscapeCancels = transform( "Name the board; Enter saves, Escape cancels." );
        GoLive = transform( "Go live" );
        BackToLiveScreenBlursWait = transform( "Back to the live screen · blurs wait for the next freeze" );
        BackToTheLiveScreen = transform( "Back to the live screen" );
    }

    public override string CanvasPositionReset { get; }

    public override string NoRecentBoard { get; }

    public override string NoOtherBoardOpens { get; }

    public override string ThatChangeCouldNotBeMade { get; }

    public override string NameThePageEnterSavesEscapeCancels { get; }

    public override string EnterANameEnterSavesEscapeCancels { get; }

    public override string SceneChanged { get; }

    public override string NameTheBoardEnterSavesEscapeCancels { get; }

    public override string GoLive { get; }

    public override string BackToLiveScreenBlursWait { get; }

    public override string BackToTheLiveScreen { get; }
}
