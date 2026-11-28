using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Wayscriber's board switches: making boards for an empty slot, Space+drag and the status bar's Moved.</summary>
public sealed class BoardSwitchesTests
{
    [Fact]
    public void ASlotKeyPastTheLastBoardMakesBoardsUpToItWhenAsked( )
    {
        var s = Scenario.Start( new AppConfig { Boards = new( ) { AutoCreate = true } } );
        var listed = s.Session.Document.ListedBoards( )
            .Count( );

        s.Command( "switch_board_" + (listed + 2) );

        var boards = s.Session.Document.ListedBoards( )
            .ToArray( );

        Assert.Equal( listed + 2, boards.Length );
        Assert.Equal( boards[^1].Id, s.Scene.Board );
        Assert.All( boards[listed..], board => Assert.Equal( BoardTemplates.Whiteboard.Look, board.Look ) );
    }

    [Fact]
    public void WithoutAutoCreateAnEmptySlotSaysThereIsNoSuchBoard( )
    {
        var s = Scenario.Start( );
        var document = s.Session.Document;
        var slot = document.ListedBoards( )
            .Count( ) + 1;

        s.Command( "switch_board_" + slot );

        Assert.Same( document, s.Session.Document );
        Assert.Equal( "No board " + slot, s.App.State.Notices.Text );
    }

    [Fact]
    public void AtTheBoardLimitNothingIsMadeAndTheLimitIsNamed( )
    {
        var s = Scenario.Start( new AppConfig { Boards = new( ) { AutoCreate = true, MaxCount = BoardsConfig.SmallestMaxCount } } );
        var document = s.Session.Document;

        s.Command( "switch_board_9" );

        Assert.Same( document, s.Session.Document );
        Assert.Contains( BoardsConfig.SmallestMaxCount.ToString( System.Globalization.CultureInfo.InvariantCulture ), s.App.State.Notices.Text );
    }

    [Fact]
    public void WithPanningOffSpaceDragDoesNotMoveABoard( )
    {
        var s = Drag( Scenario
            .Start( new AppConfig { Boards = new( ) { PanEnabled = false } } )
            .Command( CommandNames.ToggleWhiteboard ) );

        Assert.Equal( default, s.App.State.Viewport.Offset );
    }

    [Fact]
    public void TurningPanningOffShowsTheBoardFromItsStartAndOnAgainWhereItWasMoved( )
    {
        var s = Drag( Scenario
            .Start( )
            .Command( CommandNames.ToggleWhiteboard ) );
        var moved = s.App.State.Viewport.Offset;
        Assert.NotEqual( default, moved );

        s.App.ApplyConfiguration( s.App.State.Config with { Boards = s.App.State.Config.Boards with { PanEnabled = false } } );
        Assert.Equal( default, s.App.State.Viewport.Offset );

        s.App.ApplyConfiguration( s.App.State.Config with { Boards = s.App.State.Config.Boards with { PanEnabled = true } } );
        Assert.Equal( moved, s.App.State.Viewport.Offset );
    }

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void TheStatusBarSaysMovedOnlyWhenThePanBadgeIsOn( bool badge )
    {
        var s = Drag( Scenario
            .Start( new AppConfig { Boards = new( ) { ShowPanBadge = badge } }, size: new( 1280, 800 ) )
            .Command( CommandNames.ToggleWhiteboard ) );

        var status = Assert.IsType<StatusVisual>( s
            .App.Build( )
            .Single( node => node.Key.Owner == TestNodeNames.Status )
            .Payload );

        Assert.Equal( badge, status.Text.Contains( "Moved", StringComparison.Ordinal ) );
    }

    private static Scenario Drag( Scenario s ) =>
        s
            .Key( TestKeys.Space )
            .Press( 600, 400 )
            .Move( 550, 380 )
            .Move( 500, 350 )
            .Release( )
            .Key( TestKeys.Space, pressed: false );
}
