using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class BoardBadgeTests
{
    [Fact]
    public void TheDefaultBadgeFollowsBoardPageAndNameChangesWhileTheStatusBarIsHidden( )
    {
        var s = Scenario.Start( );
        Assert.Null( Badge( s ) );
        s.Command( CommandNames.ToggleStatusBar );
        Assert.Equal( "Board 1/3: Transparent | Page 1/1", Label( s ) );
        s
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.NewScene );

        Assert.Equal( "Board 2/3: Whiteboard | Page 2/2", Label( s ) );
        s
            .Command( CommandNames.PreviousScene )
            .Command( CommandNames.RenameBoard )
            .Text( "Teaching" )
            .Key( TestKeys.Enter );

        Assert.Equal( "Board 2/3: Teaching | Page 1/2", Label( s ) );
        s.Advance( 30_000 );
        Assert.Equal( "Board 2/3: Teaching | Page 1/2", Label( s ) );
        s.Command( CommandNames.ToggleStatusBar );
        Assert.Null( Badge( s ) );
    }

    [Fact]
    public void VisibilityOverridesAreRuntimeOnlyAndUnrelatedReloadsKeepThem( )
    {
        var config = new AppConfig { Overlay = new( ) { FloatingBadgeAlways = true } };
        var s = Scenario.Start( config );
        Assert.NotNull( Badge( s ) );
        s.Command( CommandNames.ToggleFloatingBadge );
        Assert.Null( Badge( s ) );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );
        s.App.ApplyConfiguration( config with { Drawing = config.Drawing with { DefaultThickness = 12 } } );
        Assert.Null( Badge( s ) );
        s.App.ApplyConfiguration( config with { Overlay = config.Overlay with { ShowFloatingBadge = false } } );
        s.App.ApplyConfiguration( config );
        Assert.NotNull( Badge( s ) );
    }

    [Fact]
    public void BoardNumbersFollowThePinnedListAndNumberedBoardCommands( )
    {
        var s = Scenario
            .Start( new AppConfig { Overlay = new( ) { ShowStatusBar = false } } )
            .Command( CommandNames.PinBoard, BoardId.Whiteboard );

        Assert.Equal( "Board 2/3: Transparent | Page 1/1", Label( s ) );
        s.Command( CommandNames.SwitchBoard1 );
        Assert.Equal( "Board 1/3: Whiteboard | Page 1/1", Label( s ) );
    }

    [Theory]
    [InlineData( CommandNames.TogglePresenterMode )]
    [InlineData( CommandNames.ToggleFocusMode )]
    [InlineData( CommandNames.TogglePassthrough )]
    public void ChromeModesHideAndRestoreWithoutChangingBadgePreference( string mode )
    {
        var config = new AppConfig { Overlay = new( ) { FloatingBadgeAlways = true } };
        var s = Scenario.Start( config );
        s.App.PassthroughSupported = true;
        Assert.NotNull( Badge( s ) );
        s.Command( mode );
        Assert.Null( Badge( s ) );
        s
            .Command( CommandNames.ToggleFloatingBadge )
            .Command( CommandNames.ToggleFloatingBadge );

        Assert.Null( Badge( s ) );
        s.Command( mode );
        Assert.NotNull( Badge( s ) );
        Assert.True( s.App.State.FloatingBadgeVisible );
    }

    [Fact]
    public void FocusHidesTheBadgeWhenItIsTheOnlyChromeShowing( )
    {
        var config = new AppConfig { Overlay = new( ) { ShowStatusBar = false }, Toolbar = new( ) { Visible = false } };
        var s = Scenario.Start( config );
        Assert.NotNull( Badge( s ) );
        s.Command( CommandNames.ToggleFocusMode );
        Assert.Equal( ChromeMode.Focus, s.App.State.ChromeMode );
        Assert.Null( Badge( s ) );
        Assert.False( s.App.State.Toolbar.Visible );
        s.Command( CommandNames.ToggleFocusMode );
        Assert.NotNull( Badge( s ) );
    }

    [Fact]
    public void BadgeTogglesDuringAStrokeAndItsAreaStillLetsTheCanvasDraw( )
    {
        var config = new AppConfig { Overlay = new( ) { ShowStatusBar = false } };
        var s = Scenario.Start( config );
        var point = Badge( s )!.Bounds.Center;
        s
            .Press( point.X, point.Y )
            .Move( point.X + 40, point.Y + 20 )
            .Command( CommandNames.ToggleFloatingBadge );

        Assert.True( s.App.HasGesture );
        s
            .Command( CommandNames.ToggleFloatingBadge )
            .Release( );

        Assert.Single( s.Scene.Shapes );
        Assert.Equal( 1, s.UndoCount );
        Assert.NotNull( Badge( s ) );
    }

    [Fact]
    public void TooSmallOutputsOmitTheBadgeAndLongNamesStayBounded( )
    {
        var config = new AppConfig { Overlay = new( ) { ShowStatusBar = false } };
        Assert.Null( Badge( Scenario.Start( config, size: new( 40, 40 ) ) ) );
        var s = Scenario
            .Start( config )
            .Command( CommandNames.RenameBoard )
            .Text( new string( 'x', 64 ) )
            .Key( TestKeys.Enter );

        Assert.Contains( "xxxxxxxxxxxxxxxxxxxx…", Label( s ), StringComparison.Ordinal );
        Assert.InRange( Badge( s )!.Bounds.Width, 1, 784 );
    }

    private static DisplayNode? Badge( Scenario s ) => s
        .App.Build( )
        .SingleOrDefault( node => node.Key.Owner == "board-badge" );

    private static string Label( Scenario s ) => Assert.IsType<ChipVisual>( Badge( s )!.Payload ).Label;
}
