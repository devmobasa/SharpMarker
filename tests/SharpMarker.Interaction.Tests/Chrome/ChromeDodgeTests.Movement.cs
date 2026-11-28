using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class ChromeDodgeTests
{
    [Fact]
    public void ChromeClearOfTheContactStaysWhereItRests( )
    {
        Assert.Equal( default, DodgeGeometry.Away( new( 100, 8, 500, 56 ), Output, new( new( 300, 200 ), 43 ) ) );
    }

    /// <summary>A toolbar at the top tucks up over the edge, the shortest way clear of a stroke just below it.</summary>
    [Fact]
    public void ChromeByAnEdgeTucksOverIt( )
    {
        var away = DodgeGeometry.Away( new( 100, 8, 500, 56 ), Output, new( new( 300, 70 ), 43 ) );

        Assert.Equal( new Vector2( 0, -29 ), away );
    }

    /// <summary>No way goes further than off the output: a wide contact at the edge hides the chrome over it, as that is still the shortest.</summary>
    [Fact]
    public void AMoveStopsOnceTheChromeIsOffTheOutput( )
    {
        var away = DodgeGeometry.Away( new( 100, 8, 500, 56 ), Output, new( new( 300, 20 ), 60 ) );

        Assert.Equal( new Vector2( 0, -56 ), away );
    }

    /// <summary>A contact right at the edge leaves less room over it than past it, so the chrome goes to the other side of the contact.</summary>
    [Fact]
    public void AContactAtTheEdgeSendsChromeToTheOtherSide( )
    {
        var away = DodgeGeometry.Away( new( 100, 8, 500, 56 ), Output, new( new( 300, 10 ), 43 ) );

        Assert.Equal( new Vector2( 0, 45 ), away );
    }

    /// <summary>Chrome in the middle goes the shortest way: a little left of a contact at its right end.</summary>
    [Fact]
    public void ChromeInTheMiddleGoesTheShortestWay( )
    {
        var away = DodgeGeometry.Away( new( 400, 300, 600, 340 ), Output, new( new( 590, 320 ), 20 ) );

        Assert.Equal( new Vector2( -30, 0 ), away );
    }

    /// <summary>The way already taken is kept while it is nearly as short, so chrome does not flip sides as the contact moves along it.</summary>
    [Fact]
    public void TheWayTakenIsKeptWhileItIsNearlyAsShort( )
    {
        var resting = new Rect2( 400, 300, 600, 340 );
        var contact = new DodgeContact( new( 505, 320 ), 20 );

        Assert.Equal( new Vector2( 0, -40 ), DodgeGeometry.Away( resting, Output, contact ) );
        Assert.Equal( new Vector2( 0, 40 ), DodgeGeometry.Away( resting, Output, contact, new( 0, 10 ) ) );
        Assert.Equal( new Vector2( 0, -40 ), DodgeGeometry.Away( resting, Output, contact, new( -10, 0 ) ) );
    }

    /// <summary>The slide eases out over 140 ms, waits 600 ms once the contact has gone, and eases home over 220 ms, on deadlines of its own.</summary>
    [Fact]
    public void TheSlideEasesOutWaitsAndComesHome( )
    {
        var time = new ManualTimeProvider( );
        var clock = new InteractionClock( time );
        var dodge = new ChromeDodge( clock );
        var resting = new Rect2( 100, 8, 500, 56 );
        var contact = new DodgeContact( new( 300, 70 ), 43 );

        dodge.Update( clock.Timestamp, resting, Output, contact );
        Assert.Equal( default, dodge.Offset );
        Assert.NotNull( dodge.NextDeadline );

        time.Advance( TimeSpan.FromMilliseconds( 70 ) );
        dodge.Tick( clock.Timestamp, resting, Output, contact );
        Assert.InRange( dodge.Offset.Y, -28.9f, -20 );

        time.Advance( TimeSpan.FromMilliseconds( 80 ) );
        dodge.Tick( clock.Timestamp, resting, Output, contact );
        Assert.Equal( new Vector2( 0, -29 ), dodge.Offset );

        dodge.Update( clock.Timestamp, resting, Output, null );
        time.Advance( TimeSpan.FromMilliseconds( 500 ) );
        dodge.Tick( clock.Timestamp, resting, Output, null );
        Assert.Equal( new Vector2( 0, -29 ), dodge.Offset );

        time.Advance( TimeSpan.FromMilliseconds( 100 ) );
        dodge.Tick( clock.Timestamp, resting, Output, null );
        time.Advance( TimeSpan.FromMilliseconds( 230 ) );
        dodge.Tick( clock.Timestamp, resting, Output, null );
        Assert.Equal( default, dodge.Offset );
        Assert.Null( dodge.NextDeadline );
    }

    /// <summary>A surface drawn shifted is hit where it shows and handed input where it rests, by the router alone.</summary>
    [Fact]
    public void TheRouterHitsAShiftedSurfaceWhereItShows( )
    {
        var stack = new SurfaceStack( );
        var chip = new ShiftedChip( new( 100, 100, 200, 140 ) ) { Shift = new( 0, 300 ) };
        stack.Push( chip );
        var router = new InputRouter( stack );

        router.Route( new PointerButton( 0, new( 150, 120 ), MouseButton.Left, true, Modifiers.None ) );
        Assert.Null( chip.Pressed );
        router.Route( new PointerButton( 0, new( 150, 120 ), MouseButton.Left, false, Modifiers.None ) );

        router.Route( new PointerButton( 0, new( 150, 420 ), MouseButton.Left, true, Modifiers.None ) );

        Assert.Equal( new Point2( 150, 120 ), chip.Pressed );
    }

    [Fact]
    public void AStrokeNearTheToolbarSlidesItAsideAndItComesBackAfter( )
    {
        var s = Scenario.Start( Scenario.StillToolbar( ), size: Output );
        var rest = Toolbar( s );
        var x = rest.Center.X;

        s
            .Press( x, rest.Bottom + 200 )
            .Move( x, rest.Bottom + 100 )
            .Move( x, rest.Bottom + 20 )
            .Advance( 200 );

        var shift = Shift( s );
        Assert.True( shift is { Y: < 0, X: 0 }, $"The toolbar goes up, found {shift}" );
        Assert.True( rest.Bottom + shift.Y <= rest.Bottom + 20 - 43, $"The toolbar clears the stroke, found {shift}" );

        s
            .Release( )
            .Advance( 300 );

        Assert.Single( s.Scene.Shapes );
        Assert.Equal( shift, Shift( s ) );

        s
            .Advance( 400 )
            .Advance( 300 );

        Assert.Equal( default, Shift( s ) );
        Assert.Null( s.App.NextDelay( ) );
    }

    /// <summary>A pointer merely hovering beside or over the toolbar moves nothing, so the controls stay where a hand reaches for them.</summary>
    [Fact]
    public void AHoveringPointerMovesNothing( )
    {
        var s = Scenario.Start( Scenario.StillToolbar( ), size: Output );
        var rest = Toolbar( s );

        s
            .Move( rest.Center.X, rest.Bottom + 10 )
            .Advance( 200 )
            .Move( rest.Center.X, rest.Center.Y )
            .Advance( 200 );

        Assert.Equal( default, Shift( s ) );
        Assert.Equal( rest, Toolbar( s ) );
    }

    /// <summary>
    /// While the toolbar is aside, it is hit where it shows and the place it left reaches the canvas, from the very frame it is drawn there.
    /// </summary>
    [Fact]
    public void TheToolbarIsHitWhereItShowsWhileAside( )
    {
        var s = Scenario.Start( Scenario.StillToolbar( ), size: Output );
        var rest = Toolbar( s );
        s
            .Press( rest.Center.X, rest.Bottom + 200 )
            .Move( rest.Center.X, rest.Bottom + 20 )
            .Advance( 200 )
            .Release( );

        var shift = Shift( s );
        var shown = s
            .App.Build( )
            .First( node => node.Key.Owner.StartsWith( TestNodeNames.Toolbar, StringComparison.Ordinal ) &&
                            node.Bounds.Translate( node.Offset )
                                .Top >=
                            0 &&
                            node.Bounds.Width > 8 )
            .Bounds.Translate( shift );

        s.Move( shown.Center.X, shown.Center.Y );
        Assert.Equal( "toolbar", s.App.Router.PointerOwner?.Value );

        var vacated = new Point2( rest.Center.X, rest.Bottom - 4 );
        Assert.True( vacated.Y > rest.Bottom + shift.Y, "The point was the toolbar's and is bare now" );
        s
            .Press( vacated.X, vacated.Y )
            .Move( vacated.X + 30, vacated.Y )
            .Release( );

        Assert.Equal( 2, s.Scene.Shapes.Length );
    }

    [Fact]
    public void TheStatusLineAndZoomPillTuckDownFromAStrokeNearTheBottom( )
    {
        var s = Scenario.Start( Scenario.StillToolbar( ), size: Output );

        s
            .Press( 640, 600 )
            .Move( 100, 750 )
            .Advance( 200 );

        Assert.True( Offset( s, TestNodeNames.Status )
                         .Y >
                     0, $"The status line tucks down, found {Offset( s, TestNodeNames.Status )}" );

        s
            .Move( 1150, 750 )
            .Advance( 200 );

        Assert.True( Offset( s, TestNodeNames.ZoomPill )
                         .Y >
                     0, $"The zoom pill tucks down, found {Offset( s, TestNodeNames.ZoomPill )}" );
    }

    /// <summary>The input HUD's row of chips slides aside too, though it takes no input.</summary>
    [Fact]
    public void TheInputHudSlidesAside( )
    {
        var config = Scenario.StillToolbar( ) with { InputHud = new( ) { Enabled = true, DisplayMs = 5000 } };
        var s = Scenario
            .Start( config, size: Output )
            .Key( TestKeys.CtrlZ );

        var chip = s
            .App.Build( )
            .First( node => node.Key.Owner.StartsWith( "input-hud:", StringComparison.Ordinal ) ).Bounds;

        s
            .Press( chip.Center.X, chip.Top - 200 )
            .Move( chip.Center.X, chip.Top - 20 )
            .Advance( 200 );

        Assert.NotEqual( default, Offset( s, "input-hud:" ) );
    }

    /// <summary>
    /// A control pressed while aside stays where it shows until it is let go, even past the time it would go home, so the press works: a colour
    /// on the toolbar's style row, clicked while the toolbar is aside, is chosen.
    /// </summary>
    [Theory]
    [InlineData( 0.5f )]
    [InlineData( 1f )]
    [InlineData( 1.5f )]
    [InlineData( 2f )]
    public void AControlPressedAsideStaysUntilLetGo( float scale )
    {
        var config = Scenario.StillToolbar( new AppConfig { Toolbar = new( ) { Scale = scale } } );
        var s = Scenario.Start( config, size: new( 3840, 2160 ) );
        var rest = Toolbar( s );
        s
            .Press( rest.Center.X, rest.Bottom + 200 )
            .Move( rest.Center.X, rest.Bottom + 20 )
            .Advance( 200 )
            .Release( );

        var shift = Shift( s );
        var swatch = s
            .App.Build( )
            .First( node => node.Key.Owner.StartsWith( TestNodeNames.Toolbar, StringComparison.Ordinal ) &&
                            node.Payload is WidgetVisual { Color: { R: < 100, G: > 100, B: < 100 } } &&
                            node.Bounds.Translate( node.Offset )
                                .Top >=
                            0 );

        var shown = swatch.Bounds.Translate( swatch.Offset ).Center;

        Assert.NotEqual( (( WidgetVisual ) swatch.Payload).Color, s.Session.Tools.StyleFor( Tool.Pen ).Stroke );

        s
            .Press( shown.X, shown.Y )
            .Advance( 400 )
            .Advance( 400 )
            .Advance( 300 );

        Assert.Equal( shift, Shift( s ) );
        s.Release( );

        Assert.Equal( (( WidgetVisual ) swatch.Payload).Color, s.Session.Tools.StyleFor( Tool.Pen )
            .Stroke );

        s
            .Advance( 700 )
            .Advance( 300 );

        Assert.Equal( default, Shift( s ) );
    }

    /// <summary>Chrome stays aside while the stroke goes on elsewhere, and goes home only once the stroke has ended.</summary>
    [Fact]
    public void ChromeGoesHomeOnlyOnceTheStrokeHasEnded( )
    {
        var s = Scenario.Start( Scenario.StillToolbar( ), size: Output );
        var rest = Toolbar( s );
        s
            .Press( rest.Center.X, rest.Bottom + 200 )
            .Move( rest.Center.X, rest.Bottom + 20 )
            .Advance( 200 );

        var shift = Shift( s );

        s
            .Move( rest.Center.X, 600 )
            .Advance( 400 )
            .Advance( 400 )
            .Advance( 400 );

        Assert.Equal( shift, Shift( s ) );

        s
            .Release( )
            .Advance( 400 )
            .Advance( 400 )
            .Advance( 300 );

        Assert.Equal( default, Shift( s ) );
    }

    /// <summary>Chrome aside that a stroke then comes to, where its home is clear, goes home at once rather than stay over the ink.</summary>
    [Fact]
    public void ChromeInTheWayWhereItShowsGoesHomeAtOnce( )
    {
        var time = new ManualTimeProvider( );
        var clock = new InteractionClock( time );
        var dodge = new ChromeDodge( clock );
        var resting = new Rect2( 400, 300, 600, 340 );
        dodge.Update( clock.Timestamp, resting, Output, new( new( 505, 310 ), 43 ) );
        time.Advance( TimeSpan.FromMilliseconds( 200 ) );
        dodge.Tick( clock.Timestamp, resting, Output, new( new( 505, 310 ), 43 ) );
        Assert.Equal( new Vector2( 0, 53 ), dodge.Offset );

        dodge.Update( clock.Timestamp, resting, Output, new( new( 505, 390 ), 43 ) );
        time.Advance( TimeSpan.FromMilliseconds( 230 ) );
        dodge.Tick( clock.Timestamp, resting, Output, new( new( 505, 390 ), 43 ) );

        Assert.Equal( default, dodge.Offset );
    }

    /// <summary>A press on the toolbar itself, such as dragging it by its grip, is no contact: nothing dodges it.</summary>
    [Fact]
    public void APressOnChromeIsNoContact( )
    {
        var s = Scenario.Start( Scenario.StillToolbar( ), size: Output );
        var rest = Toolbar( s );
        var grip = s
            .App.Build( )
            .First( node => node.Key.Owner.StartsWith( TestNodeNames.Toolbar, StringComparison.Ordinal ) &&
                node.Key.Owner.EndsWith( "grip", StringComparison.Ordinal ) )
            .Bounds.Center;

        s
            .Press( grip.X, grip.Y )
            .Move( grip.X + 4, grip.Y + 60 )
            .Advance( 200 );

        Assert.Equal( default, Shift( s ) );
        Assert.Equal( default, Offset( s, TestNodeNames.Status ) );
        s.Release( );
        Assert.Empty( s.Scene.Shapes );
        Assert.NotEqual( rest.Top, Toolbar( s )
            .Top );
    }

    /// <summary>A chip the press itself brings up under a pointer at rest dodges at once, without waiting for another input.</summary>
    [Fact]
    public void AChipThatAppearsUnderAStillPressDodgesAtOnce( )
    {
        var config = Scenario.StillToolbar( ) with { InputHud = new( ) { Enabled = true, DisplayMs = 5000 } };
        var s = Scenario.Start( config, size: Output );

        s.Press( 640, 722 );
        var deadline = s.App.NextDelay( );

        Assert.NotNull( deadline );
        Assert.True( deadline <= TimeSpan.FromMilliseconds( 16 ) );
        s.Advance( 200 );
        Assert.NotEqual( default, Offset( s, "input-hud:" ) );
    }
}
