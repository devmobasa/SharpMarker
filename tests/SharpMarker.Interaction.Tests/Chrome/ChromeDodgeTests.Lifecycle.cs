using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class ChromeDodgeTests
{
    /// <summary>
    /// The input HUD keeps its place beside the toolbar where it rests, so a toolbar sliding aside does not move it back over the stroke it
    /// has just dodged.
    /// </summary>
    [Fact]
    public void TheHudStaysClearOfAStrokeWhileTheToolbarSlides( )
    {
        var start = Scenario.StillToolbar( );
        var config = start with { InputHud = new( ) { Enabled = true, DisplayMs = 5000 }, Toolbar = start.Toolbar with { PositionY = 1 } };
        var s = Scenario
            .Start( config, size: Output )
            .Key( TestKeys.CtrlZ );

        s
            .Press( 640, 500 )
            .Move( 640, 710 )
            .Advance( 200 )
            .Advance( 200 );

        var zone = new Rect2( 640 - 43, 710 - 43, 640 + 43, 710 + 43 );
        foreach ( var chip in s
                     .App.Build( )
                     .Where( node => node.Key.Owner.StartsWith( "input-hud:", StringComparison.Ordinal ) ) )
        {
            Assert.True( chip
                    .Bounds.Translate( chip.Offset )
                    .Intersect( zone ) is not { IsEmpty: false }, $"A chip over the stroke at {chip.Bounds}" );
        }
    }

    /// <summary>A command refused under a held press still lets chrome follow what it changed: the status line widened by its notice dodges at once.</summary>
    [Fact]
    public void ARefusedCommandStillLetsChromeDodge( )
    {
        var s = Scenario.Start( Scenario.StillToolbar( ), size: Output );
        s
            .Press( 300, 600 )
            .Move( 300, 780 )
            .Advance( 200 );

        Assert.Equal( default, Offset( s, TestNodeNames.Status ) );

        s.Command( CommandNames.SaveCanvasPng );

        Assert.Equal( "Finish the pointer interaction first", s.App.State.Notices.Text );
        Assert.True( s.App.NextDelay( ) <= TimeSpan.FromMilliseconds( 16 ), "The slide's first frame is due" );
        s.Advance( 200 );
        Assert.NotEqual( default, Offset( s, TestNodeNames.Status ) );
    }

    /// <summary>
    /// What changes outside an input or a command still lets chrome follow it: the fonts found during a still press tell a notice that widens
    /// the status line over the contact, and it dodges from the frame that shows it.
    /// </summary>
    [Fact]
    public void ANoticeToldOutsideAnInputStillLetsChromeDodge( )
    {
        var config = Scenario.StillToolbar( );
        var s = Scenario.Start( config with { Drawing = config.Drawing with { FontFamily = "Missing face" } }, size: Output );
        s
            .Press( 300, 600 )
            .Move( 300, 780 )
            .Advance( 200 );

        Assert.Equal( default, Offset( s, TestNodeNames.Status ) );

        s.App.ConfigureFonts( new FontCatalog( [] ) );
        s.App.Build( );

        Assert.Contains( "Missing face", s.App.State.Notices.Text, StringComparison.Ordinal );
        Assert.True( s.App.NextDelay( ) <= TimeSpan.FromMilliseconds( 16 ), "The slide's first frame is due" );
        s.Advance( 200 );
        Assert.NotEqual( default, Offset( s, TestNodeNames.Status ) );
    }

    /// <summary>A freeform polygon's press keeps chrome as far away as its own thick outline draws, not the pen's thin one.</summary>
    [Fact]
    public void AThickPolygonPressKeepsChromeFurther( )
    {
        var s = Scenario.Start( Scenario.StillToolbar( ), size: Output );
        var rest = Toolbar( s );
        s
            .Press( 640, 500 )
            .Move( 660, 520 )
            .Release( )
            .Command( CommandNames.EnterFreeformPolygonMode )
            .Command( CommandNames.SetDrawingThickness, 50f );

        s
            .Press( rest.Center.X, rest.Bottom + 55 )
            .Advance( 200 );

        Assert.NotEqual( default, Shift( s ) );
    }

    /// <summary>
    /// A pointer moving costs the input HUD nothing more while chips show, hovering or drawing a stroke: the row is laid out again only when
    /// the chips change.
    /// </summary>
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void MovingWithChipsShowingAllocatesNoMore( bool drawing )
    {
        long Moving( bool chips )
        {
            var config = Scenario.StillToolbar( ) with { InputHud = new( ) { Enabled = true, DisplayMs = 60_000, ShowMouse = false } };
            var s = Scenario.Start( config, size: Output );
            if ( chips )
            {
                s.Key( TestKeys.CtrlZ );
            }

            if ( drawing )
            {
                s.Press( 300, 300 );
            }

            for ( var step = 0; step < 20; step++ )
            {
                s.Move( 300 + step, 300 );
            }

            var before = GC.GetAllocatedBytesForCurrentThread( );
            for ( var step = 0; step < 200; step++ )
            {
                s.Move( 300 + step % 50, 320 );
            }

            return GC.GetAllocatedBytesForCurrentThread( ) - before;
        }

        var bare = Moving( false );
        var showing = Moving( true );

        Assert.True( showing <= bare + 16_384, $"{showing} bytes with a chip, {bare} without" );
    }

    /// <summary>Following a stroke costs the chrome nothing: a stroke with the status line showing allocates as much with dodging on as off.</summary>
    [Fact]
    public void FollowingAStrokeAllocatesNothing( )
    {
        static long Stroke( bool dodge )
        {
            var config = Scenario.StillToolbar( );
            var s = Scenario.Start( config with { Overlay = config.Overlay with { ControlsDodge = dodge } }, size: Output );
            s.Press( 300, 300 );
            for ( var step = 0; step < 20; step++ )
            {
                s.Move( 300 + step, 300 );
            }

            var before = GC.GetAllocatedBytesForCurrentThread( );
            for ( var step = 0; step < 200; step++ )
            {
                s.Move( 300 + step % 50, 320 );
            }

            return GC.GetAllocatedBytesForCurrentThread( ) - before;
        }

        // Both paths warm up first, and each mode keeps its least of three: a one-time JIT or first-use allocation is not a cost of following a
        // stroke, while an allocation per move, 200 of them, shows in every run.
        Stroke( false );
        Stroke( true );
        var off = Enumerable
            .Range( 0, 3 )
            .Min( _ => Stroke( false ) );

        var on = Enumerable
            .Range( 0, 3 )
            .Min( _ => Stroke( true ) );

        Assert.True( on <= off + 4_096, $"{on} bytes dodging, {off} not" );
    }

    /// <summary>Turning the setting off in a reload puts chrome aside home at once.</summary>
    [Fact]
    public void TurningTheSettingOffPutsChromeHomeAtOnce( )
    {
        var config = Scenario.StillToolbar( );
        var s = Scenario.Start( config, size: Output );
        var rest = Toolbar( s );
        s
            .Press( rest.Center.X, rest.Bottom + 200 )
            .Move( rest.Center.X, rest.Bottom + 20 )
            .Advance( 200 );

        Assert.NotEqual( default, Shift( s ) );

        s.App.ApplyConfiguration( config with { Overlay = config.Overlay with { ControlsDodge = false } } );

        Assert.Equal( default, Shift( s ) );
    }

    /// <summary>With the setting off nothing moves, and turning it off puts chrome home at once.</summary>
    [Fact]
    public void TheSettingTurnsItOff( )
    {
        var config = Scenario.StillToolbar( ) with { Overlay = new( ) { ControlsDodge = false } };
        var s = Scenario.Start( config, size: Output );
        var rest = Toolbar( s );

        s
            .Press( rest.Center.X, rest.Bottom + 200 )
            .Move( rest.Center.X, rest.Bottom + 20 )
            .Advance( 200 );

        Assert.Equal( default, Shift( s ) );
    }

    /// <summary>Hiding the overlay puts every piece of chrome home, so the next showing starts with it in place.</summary>
    [Fact]
    public void HidingPutsTheChromeHome( )
    {
        var s = Scenario.Start( Scenario.StillToolbar( ), size: Output );
        var rest = Toolbar( s );
        s
            .Press( rest.Center.X, rest.Bottom + 200 )
            .Move( rest.Center.X, rest.Bottom + 20 )
            .Advance( 200 )
            .Release( );

        Assert.NotEqual( default, Shift( s ) );

        s.App.Suspend( );

        Assert.Equal( default, Shift( s ) );
    }

    private static Rect2 Toolbar( Scenario s ) => s
        .App.Build( )
        .Where( node => node.Key.Owner.StartsWith( TestNodeNames.Toolbar, StringComparison.Ordinal ) && node.Key.Layer == NodeLayer.Chrome )
        .Select( node => node.Bounds )
        .Aggregate( ( a, b ) => a.Union( b ) );

    private static Vector2 Shift( Scenario s ) => Offset( s, TestNodeNames.Toolbar );

    private static Vector2 Offset( Scenario s, string owner ) =>
        s
            .App.Build( )
            .First( node => node.Key.Owner.StartsWith( owner, StringComparison.Ordinal ) ).Offset;
}
