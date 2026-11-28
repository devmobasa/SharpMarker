using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class RecentBoardTests
{
    [Theory]
    [InlineData( 1 )]
    [InlineData( 2 )]
    [InlineData( 3 )]
    [InlineData( 4 )]
    [InlineData( 5 )]
    [InlineData( 6 )]
    [InlineData( 7 )]
    [InlineData( 8 )]
    [InlineData( 9 )]
    public void NumberedBoardSlotsRememberTheBoardLeft( int slot )
    {
        var s = Scenario.Start( );
        for ( var index = 0; index < RecentBoardSetup.AdditionalBoards; index++ )
        {
            s.Command( CommandNames.NewBoard );
        }

        var boards = s.Session.Document
            .ListedBoards( )
            .ToArray( );
        var target = boards[slot - 1].Id;
        var before = boards.First( board => board.Id != target ).Id;
        s
            .Command( CommandNames.SwitchBoard, before )
            .Command( "switch_board_" + slot );

        Assert.Equal( target, s.Scene.Board );

        s.Command( CommandNames.BoardSwitchRecent );

        Assert.Equal( before, s.Scene.Board );
    }

    [Fact]
    public void AnEmptyRecentBoardAtThePageLimitIsRefusedWithoutChangingTheSession( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.MovePageToBoard, BoardId.Blackboard );
        for ( var page = 1; page < DocumentEdits.SceneLimit; page++ )
        {
            s.Command( CommandNames.NewScene );
        }

        var before = s.Session;
        s.Command( CommandNames.BoardSwitchRecent );

        Assert.Same( before, s.Session );
        Assert.Equal( BoardId.Blackboard, s.Scene.Board );
        Assert.Equal( "Page limit of 100 reached", s.App.State.Notices.Text );
    }

    [Fact]
    public void RecentLeavesPassthroughAsOtherBoardSwitchesDo( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.ReturnToTransparent );
        s.App.PassthroughSupported = true;
        s.Command( CommandNames.TogglePassthrough );
        Assert.True( s.App.Passthrough );

        s.Command( CommandNames.BoardSwitchRecent );

        Assert.Equal( BoardId.Whiteboard, s.Scene.Board );
        Assert.False( s.App.Passthrough );
    }

    [Theory]
    [InlineData( CommandNames.ToggleWhiteboard )]
    [InlineData( CommandNames.NextBoard )]
    [InlineData( CommandNames.PreviousBoard )]
    [InlineData( CommandNames.SwitchBoard2 )]
    [InlineData( CommandNames.NewBoard )]
    public void EveryBoardRouteRecordsTheBoardLeftAndRecentToggles( string route )
    {
        var s = Scenario
            .Start( )
            .Command( route );
        var board = s.Scene.Board;
        Assert.NotEqual( BoardId.Overlay, board );

        s.Command( CommandNames.BoardSwitchRecent );

        Assert.Equal( BoardId.Overlay, s.Scene.Board );

        s.Command( CommandNames.BoardSwitchRecent );

        Assert.Equal( board, s.Scene.Board );
    }

    [Fact]
    public void PanelAndPaletteSwitchesRecordTheBoardLeft( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleSceneList )
            .Key( TestKeys.Tab )
            .Key( TestKeys.Down )
            .Key( TestKeys.Enter );

        Assert.Equal( BoardId.Whiteboard, s.Scene.Board );

        s
            .Command( CommandNames.BoardSwitchRecent )
            .Command( CommandNames.ToggleSceneList )
            .Command( CommandNames.OpenCommandPalette )
            .Text( "Go to board 3" )
            .Key( TestKeys.Enter );

        Assert.Equal( BoardId.Blackboard, s.Scene.Board );

        s.Command( CommandNames.BoardSwitchRecent );

        Assert.Equal( BoardId.Overlay, s.Scene.Board );
    }

    [Fact]
    public void PageMovesAndLaunchSelectionAlsoRecordTheBoardLeft( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.MovePageToBoard, BoardId.Whiteboard );
        Assert.Equal( BoardId.Whiteboard, s.Scene.Board );

        s.Command( CommandNames.BoardSwitchRecent );

        Assert.Equal( BoardId.Overlay, s.Scene.Board );

        s.App.ApplyStart( "blackboard" );
        s.Command( CommandNames.BoardSwitchRecent );

        Assert.Equal( BoardId.Overlay, s.Scene.Board );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void DeletedRecentBoardsAreNotRecreatedIncludingDeletionOfTheActiveBoard( bool active )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleWhiteboard );
        if ( !active )
        {
            s.Command( CommandNames.ReturnToTransparent );
        }

        s.Command( CommandNames.DeleteBoard, BoardId.Whiteboard );
        var before = s.Session;

        s.Command( CommandNames.BoardSwitchRecent );

        Assert.Same( before, s.Session );
        Assert.Null( s.Session.Document.FindBoard( BoardId.Whiteboard ) );
        Assert.Equal( "No recent board", s.App.State.Notices.Text );
    }

    [Fact]
    public void NoRecentBoardShowsANoticeAndAnUnchangedSwitchDoesNotReplaceHistory( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.BoardSwitchRecent );
        Assert.Equal( "No recent board", s.App.State.Notices.Text );

        s
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.SwitchBoard, BoardId.Whiteboard )
            .Command( CommandNames.BoardSwitchRecent );

        Assert.Equal( BoardId.Overlay, s.Scene.Board );
    }

    [Fact]
    public void RecentUsesTheSameFreezeSettlementAsOtherBoardSwitchesAndCanBeRebound( )
    {
        var config = new AppConfig( );
        config = config with { Keybindings = config.Keybindings.SetItem( new( "boards.switch-recent" ), ["Ctrl+Alt+J"] ) };
        var s = Scenario
            .Start( config )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.ReturnToTransparent )
            .Command( CommandNames.ToggleFreeze );

        s.Key( TestKeys.CtrlAltJ );

        Assert.Equal( BoardId.Whiteboard, s.Scene.Board );
        Assert.Null( s.App.State.Viewport.Frozen );
        Assert.False( s.App.State.Operations.IsBusy( OperationSlot.ZoomFreeze ) );
    }
}

file static class RecentBoardSetup
{
    internal const int AdditionalBoards = 6;
}
