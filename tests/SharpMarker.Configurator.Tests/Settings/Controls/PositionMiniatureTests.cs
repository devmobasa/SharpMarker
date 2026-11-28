using Avalonia;
using Avalonia.Input;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>The miniature screens' geometry: places, arrow moves, the chrome a draft shows, what gives way, and the toolbar's drag.</summary>
public sealed class PositionMiniatureTests
{
    [Fact]
    public void TheScreenHasTheOutputsSixteenByNineShape( )
    {
        Assert.Equal( 16.0 / 9, PositionMiniature.Width / PositionMiniature.Height, 6 );
    }

    [Theory]
    [InlineData( "BottomCenter", Key.Left, "BottomLeft" )]
    [InlineData( "BottomCenter", Key.Right, "BottomRight" )]
    [InlineData( "BottomCenter", Key.Up, "TopCenter" )]
    [InlineData( "BottomCenter", Key.Down, null )]
    [InlineData( "TopLeft", Key.Left, null )]
    [InlineData( "TopLeft", Key.Up, null )]
    [InlineData( "TopLeft", Key.Down, "BottomLeft" )]
    [InlineData( "TopRight", Key.Left, "TopCenter" )]
    [InlineData( "BottomRight", Key.Right, null )]
    [InlineData( "BottomLeft", Key.Enter, null )]
    public void ArrowsMoveAlongTheInputHudsRowsAndColumnsAndStopAtTheEdges( string from, Key key, string? expected )
    {
        var start = PickerPlaces.Edges.Single( place => place.Token == from );

        Assert.Equal( expected, PickerPlaces.Neighbour( PickerPlaces.Edges, start, key )?.Token );
    }

    [Theory]
    [InlineData( "TopLeft", Key.Right, "TopRight" )]
    [InlineData( "TopRight", Key.Down, "BottomRight" )]
    [InlineData( "BottomRight", Key.Left, "BottomLeft" )]
    [InlineData( "BottomLeft", Key.Up, "TopLeft" )]
    [InlineData( "TopRight", Key.Right, null )]
    public void ArrowsMoveBetweenTheCorners( string from, Key key, string? expected )
    {
        var start = PickerPlaces.Corners.Single( place => place.Token == from );

        Assert.Equal( expected, PickerPlaces.Neighbour( PickerPlaces.Corners, start, key )?.Token );
    }

    [Fact]
    public void EveryPlaceNamesAConfigurationValue( )
    {
        Assert.All( PickerPlaces.Corners, place => Assert.True( Enum.IsDefined( Enum.Parse<BadgePosition>( place.Token ) ) ) );
        Assert.All( PickerPlaces.Edges, place => Assert.True( Enum.IsDefined( Enum.Parse<InputHudPosition>( place.Token ) ) ) );
        Assert.All( Enum.GetValues<BadgePosition>( ), corner => Assert.Equal( corner.ToString( ), PickerPlaces.Of( corner ).Token ) );
        Assert.All( Enum.GetValues<InputHudPosition>( ), place => Assert.Equal( place.ToString( ), PickerPlaces.Of( place ).Token ) );
    }

    [Fact]
    public void EveryPlaceSitsOnTheScreenWithoutOverlappingAnotherPlace( )
    {
        var screen = new Rect( 0, 0, PositionMiniature.Width, PositionMiniature.Height );
        foreach ( var subject in new[] { ScreenChrome.StatusBar, ScreenChrome.FloatingBadge } )
        {
            AssertApart( screen, PickerPlaces.Corners.Select( place => PositionMiniature.Place( subject, place ) ).ToArray( ) );
        }

        AssertApart( screen, PickerPlaces.Edges.Select( place => PositionMiniature.Place( ScreenChrome.InputHud, place ) ).ToArray( ) );
    }

    [Theory]
    [InlineData( 0f, 0f )]
    [InlineData( 0.25f, 0.8f )]
    [InlineData( 0.5f, 0.5f )]
    [InlineData( 1f, 1f )]
    public void TheToolbarsCornerMapsBackToItsFractions( float x, float y )
    {
        foreach ( var display in new[] { ToolbarDisplay.Full, ToolbarDisplay.Micro } )
        {
            var bounds = PositionMiniature.Toolbar( x, y, display );

            Assert.Equal( (x, y), PositionMiniature.ToolbarFractions( bounds.TopLeft, display ) );
        }
    }

    [Fact]
    public void ADragPastTheScreensEdgesClampsAndLandsOnWholePercents( )
    {
        var end = PositionMiniature
            .Toolbar( 1, 1, ToolbarDisplay.Full ).TopLeft;

        var third = PositionMiniature
            .Toolbar( 1 / 3f, 2 / 3f, ToolbarDisplay.Full ).TopLeft;

        Assert.Equal( (1f, 1f), PositionMiniature.ToolbarFractions( end + new Vector( 400, 400 ), ToolbarDisplay.Full ) );
        Assert.Equal( (0f, 0f), PositionMiniature.ToolbarFractions( new Point( -50, -50 ), ToolbarDisplay.Full ) );
        Assert.Equal( (0.33f, 0.67f), PositionMiniature.ToolbarFractions( third, ToolbarDisplay.Full ) );
        Assert.Equal( (1f, 0f), PositionMiniature.ToolbarFractions( new Point( end.X, PositionMiniature.Margin ), ToolbarDisplay.Full ) );
    }

    [Fact]
    public void TheDefaultDraftShowsTheToolbarTheZoomPillAndTheStatusBar( )
    {
        var ghosts = PositionMiniature.Ghosts( new AppConfig( ), ScreenChrome.FloatingBadge );

        Assert.Equal( new[] { ScreenChrome.Toolbar, ScreenChrome.ZoomPill, ScreenChrome.StatusBar }, ghosts.Select( ghost => ghost.Kind ) );
        Assert.Equal( new[] { ScreenChrome.Toolbar, ScreenChrome.ZoomPill }, Kinds( new AppConfig( ), ScreenChrome.StatusBar ) );
        Assert.Equal( new Rect( 182, 117, 52, 12 ), ghosts[1].Bounds );
        Assert.Equal( PositionMiniature.Toolbar( 0.5f, 0, ToolbarDisplay.Full ), ghosts[0].Bounds );
    }

    [Fact]
    public void TheZoomGhostFollowsTheAuthoredCornerAndIsOmittedFromItsOwnPicker( )
    {
        var config = new AppConfig { Overlay = new( ) { ZoomPillPosition = BadgePosition.TopLeft } };
        var ghosts = PositionMiniature.Ghosts( config, ScreenChrome.StatusBar );
        Assert.Equal( new Rect( 6, 6, 52, 12 ), ghosts.Single( ghost => ghost.Kind == ScreenChrome.ZoomPill ).Bounds );
        Assert.DoesNotContain( PositionMiniature.Ghosts( config, ScreenChrome.ZoomPill ), ghost => ghost.Kind == ScreenChrome.ZoomPill );
    }

    [Fact]
    public void TheGhostsFollowWhatTheDraftShows( )
    {
        var config = new AppConfig( );
        var shown = config with
        {
            Overlay = config.Overlay with { FloatingBadgeAlways = true, ShowZoomPill = false },
            InputHud = config.InputHud with { Enabled = true, Position = InputHudPosition.TopRight },
            Toolbar = config.Toolbar with { Display = ToolbarDisplay.Hidden }
        };

        var withoutStatusBar = config with { Overlay = config.Overlay with { ShowStatusBar = false } };
        var ghosts = PositionMiniature.Ghosts( shown, ScreenChrome.StatusBar );

        Assert.Equal( new[] { ScreenChrome.InputHud, ScreenChrome.FloatingBadge }, ghosts.Select( ghost => ghost.Kind ) );
        Assert.Equal( PositionMiniature.Place( ScreenChrome.InputHud, PickerPlaces.TopRight ), ghosts[0].Bounds );
        Assert.Equal( PositionMiniature.Place( ScreenChrome.FloatingBadge, PickerPlaces.TopLeft ), ghosts[1].Bounds );
        Assert.Equal( new[] { ScreenChrome.StatusBar, ScreenChrome.FloatingBadge }, Kinds( shown, ScreenChrome.InputHud ) );
        Assert.Equal( new[] { ScreenChrome.Toolbar, ScreenChrome.ZoomPill }, Kinds( withoutStatusBar, ScreenChrome.FloatingBadge ) );
        Assert.Equal( new[] { ScreenChrome.ZoomPill }, Kinds( config with { Toolbar = config.Toolbar with { Visible = false } }, ScreenChrome.StatusBar ) );
        Assert.Equal( new[] { ScreenChrome.ZoomPill }, Kinds( config with { Toolbar = config.Toolbar with { Enabled = false } }, ScreenChrome.StatusBar ) );
    }

    [Theory]
    [InlineData( nameof( ScreenChrome.StatusBar ), "BottomRight", nameof( ScreenChrome.ZoomPill ) )]
    [InlineData( nameof( ScreenChrome.StatusBar ), "BottomLeft", null )]
    [InlineData( nameof( ScreenChrome.StatusBar ), "TopLeft", null )]
    [InlineData( nameof( ScreenChrome.FloatingBadge ), "BottomRight", nameof( ScreenChrome.ZoomPill ) )]
    [InlineData( nameof( ScreenChrome.FloatingBadge ), "TopRight", null )]
    [InlineData( nameof( ScreenChrome.InputHud ), "TopCenter", nameof( ScreenChrome.Toolbar ) )]
    [InlineData( nameof( ScreenChrome.InputHud ), "TopLeft", null )]
    [InlineData( nameof( ScreenChrome.InputHud ), "BottomRight", null )]
    public void APlaceThatOverlapsChromeThatStaysMovesAside( string subject, string token, string? expected )
    {
        Assert.Equal( expected, MovesAsideFor( new AppConfig( ), Enum.Parse<ScreenChrome>( subject ), token )?.ToString( ) );
    }

    [Fact]
    public void OnlyChromeThatStaysPutMakesAPlaceMoveAside( )
    {
        var config = new AppConfig( );
        var crowded = config with
        {
            Overlay = config.Overlay with { StatusBarPosition = BadgePosition.TopLeft, FloatingBadgeAlways = true },
            InputHud = config.InputHud with { Enabled = true, Position = InputHudPosition.TopLeft }
        };

        var bottom = config with { Toolbar = config.Toolbar with { PositionY = 1 } };

        Assert.Equal( ScreenChrome.StatusBar, MovesAsideFor( crowded, ScreenChrome.InputHud, "TopLeft" ) );
        Assert.Equal( ScreenChrome.StatusBar, MovesAsideFor( crowded, ScreenChrome.FloatingBadge, "TopLeft" ) );
        Assert.Null( MovesAsideFor( crowded, ScreenChrome.StatusBar, "TopLeft" ) );
        Assert.Null( MovesAsideFor( bottom, ScreenChrome.InputHud, "TopCenter" ) );
        Assert.Null( MovesAsideFor( config with { Overlay = config.Overlay with { ShowZoomPill = false } }, ScreenChrome.StatusBar, "BottomRight" ) );
    }

    private static ScreenChrome[] Kinds( AppConfig config, ScreenChrome subject ) => PositionMiniature
        .Ghosts( config, subject )
        .Select( ghost => ghost.Kind )
        .ToArray( );

    private static ScreenChrome? MovesAsideFor( AppConfig config, ScreenChrome subject, string token )
    {
        var places = subject == ScreenChrome.InputHud ? PickerPlaces.Edges : PickerPlaces.Corners;
        var place = PositionMiniature.Place( subject, places.Single( candidate => candidate.Token == token ) );

        return PositionMiniature.MovesAsideFor( subject, place, PositionMiniature.Ghosts( config, subject ) );
    }

    private static void AssertApart( Rect screen, Rect[] places )
    {
        Assert.All( places, place => Assert.True( screen.Contains( place ), place.ToString( ) ) );
        for ( var index = 0; index < places.Length; index++ )
        {
            Assert.DoesNotContain( places.Skip( index + 1 ), other => other.Intersects( places[index] ) );
        }
    }
}
