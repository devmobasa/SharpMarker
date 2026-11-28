using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class InputHudTests
{
    [Fact]
    public void CtrlShiftKShowsChordsAndClicksAsChipsThatCountRepeatsAndFade( )
    {
        var s = Scenario.Start( );
        Assert.Empty( Chips( s ) );

        s.PressDefaultKey( CommandNames.ToggleInputHud, "Ctrl+Shift+K" );

        // The key that turned the HUD on is not shown.
        Assert.Empty( Chips( s ) );
        Assert.Equal( "Input HUD on", s.App.State.Notices.Text );
        s
            .Key( TestKeys.CtrlZ )
            .Key( TestKeys.CtrlZ, pressed: false )
            .Key( TestKeys.CtrlZ )
            .Key( TestKeys.CtrlZ, pressed: false );

        s
            .Press( 300, 300 )
            .Release( );

        Assert.Equal( ["Ctrl+Z ×2", "Left click"], Labels( s ) );
        Assert.All( Chips( s ), chip => Assert.Equal( 1, chip.Opacity ) );

        s.Advance( 1600 + FadeMs / 2 );

        Assert.All( Chips( s ), chip => Assert.InRange( chip.Opacity, 0.3f, 0.7f ) );

        s.Advance( FadeMs );

        Assert.Empty( Chips( s ) );
    }

    [Fact]
    public void TextTypedIntoAFieldIsNotShownButChordsAndNamedKeysAre( )
    {
        var s = On( )
            .Command( CommandNames.EnterTextMode )
            .Press( 300, 300 )
            .Release( );

        var clicks = Labels( s ).Length;

        s
            .Key( TestKeys.A, text: "a" )
            .Key( "Shift+B", text: "B" )
            .Key( TestKeys.Space, text: " " )
            .Text( "typed" )
            .Key( TestKeys.CtrlA )
            .Key( TestKeys.Enter, text: "\r" );

        Assert.Equal( ["Ctrl+A", "Enter"], Labels( s )
            .Skip( clicks ) );
    }

    [Fact]
    public void OutsideATextFieldAKeyShowsWithItsModifiers( )
    {
        var s = On( );

        s
            .Key( "Shift+F" )
            .Key( TestKeys.F12 )
            .Key( TestKeys.ArrowLeft )
            .Key( TestKeys.CtrlAltEqual );

        Assert.Equal( ["Shift+F", "F12", "←", "Ctrl+Alt+="], Labels( s ) );
    }

    [Fact]
    public void TheNewestChipsStayWithinTheConfiguredMostAndRepeatsCombineOnlyWhenAsked( )
    {
        var s = On( new( ) { MaxEntries = 2, CombineRepeats = false } );

        s
            .Key( TestKeys.ArrowLeft )
            .Key( TestKeys.ArrowRight )
            .Key( TestKeys.ArrowUp )
            .Key( TestKeys.ArrowUp );

        Assert.Equal( ["↑", "↑"], Labels( s ) );

        // A key held down repeats on its chip all the same.
        s
            .Key( TestKeys.ArrowUp, repeat: true )
            .Key( TestKeys.ArrowUp, repeat: true );

        Assert.Equal( ["↑", "↑ ×3"], Labels( s ) );
    }

    [Fact]
    public void MouseChipsFollowTheSetting( )
    {
        var s = On( );
        s
            .Scroll( 1 )
            .Scroll( 1 )
            .Press( 200, 200, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

        // Positive steps scroll up.
        Assert.Equal( ["Scroll ↑ ×2", "Right click"], Labels( s ) );

        var quiet = On( new( ) { ShowMouse = false } );
        quiet
            .Scroll( 1 )
            .Press( 200, 200 )
            .Release( );

        Assert.Empty( Chips( quiet ) );
    }

    [Fact]
    public void TheConfigurationStartsTheHudAndAReloadChangesItOnlyWhenTheSettingChanges( )
    {
        var config = new AppConfig { InputHud = new( ) { Enabled = true } };
        var s = Scenario.Start( config );
        s.Key( TestKeys.F12 );
        Assert.Equal( ["F12"], Labels( s ) );

        s.Command( CommandNames.ToggleInputHud );
        s.App.ApplyConfiguration( config with { Drawing = config.Drawing with { FontSize = 30 } } );
        s.Key( TestKeys.F12 );
        Assert.Empty( Chips( s ) );

        s.App.ApplyConfiguration( config with { InputHud = new( ) { Enabled = false } } );
        s.App.ApplyConfiguration( config );
        s.Key( TestKeys.F12 );
        Assert.Equal( ["F12"], Labels( s ) );
    }

    [Fact]
    public void TheHudTakesNoInputAndStaysWhilePresenting( )
    {
        var s = On( )
            .Command( CommandNames.TogglePresenterMode )
            .Key( TestKeys.CtrlZ );

        var chip = s
            .App.Build( )
            .First( node => node.Key.Owner.StartsWith( "input-hud:", StringComparison.Ordinal ) ).Bounds;

        s
            .Press( chip.Center.X, chip.Center.Y )
            .Move( chip.Center.X + 40, chip.Center.Y + 10 )
            .Release( );

        Assert.Single( s.Scene.Shapes );
        Assert.Contains( "Ctrl+Z", Labels( s ) );
    }

    [Theory]
    [InlineData( InputHudPosition.BottomCenter )]
    [InlineData( InputHudPosition.TopLeft )]
    [InlineData( InputHudPosition.BottomRight )]
    public void TheChipsSitWhereConfigured( InputHudPosition position )
    {
        var s = On( new( ) { Position = position } )
            .Key( TestKeys.F12 );

        var chip = s
            .App.Build( )
            .Single( node => node.Key.Owner.StartsWith( "input-hud:", StringComparison.Ordinal ) ).Bounds;

        Assert.Equal( position == InputHudPosition.TopLeft, chip.Top < 300 );
        var centre = position == InputHudPosition.BottomCenter ? 400 : position == InputHudPosition.TopLeft ? 0 : 800;
        Assert.InRange( chip.Center.X - centre, -80, 80 );
    }

    /// <summary>
    /// The owner loop waits for the HUD's own deadlines, as the overlay does, and the chips fade out within the display and fade times:
    /// each deadline holds until a tick reaches it, so the loop neither stalls nor spins.
    /// </summary>
    [Fact]
    public void FollowingItsDeadlinesTheChipsFadeOutAndTheHudGoesIdle( )
    {
        var s = On( )
            .Key( TestKeys.F12 );

        var waited = 0;
        var steps = 0;
        while ( s.App.NextDelay( ) is { } delay && steps < 200 )
        {
            var wait = ( int ) Math.Ceiling( delay.TotalMilliseconds );
            Assert.True( wait > 0 || steps == 0, "A deadline the loop has reached must move on" );
            s.Advance( Math.Max( 1, wait ) );
            waited += Math.Max( 1, wait );
            steps++;
        }

        Assert.Empty( Chips( s ) );
        Assert.Null( s.App.NextDelay( ) );
        Assert.InRange( waited, 1600 + FadeMs, 1600 + FadeMs + 40 );
        Assert.InRange( steps, 2, 40 );
    }

    [Fact]
    public void AKeyNothingElseTakesStillAsksForAFrameForItsChip( )
    {
        var s = On( );

        var outcome = s.App.Handle( new KeyEvent( 0, KeyCode.F24, "", true, false, Modifiers.None ) );

        Assert.True( outcome.Handled );
        Assert.Equal( ["F24"], Labels( s ) );
    }

    [Fact]
    public void KeysAreNamedFromTheirSymbolsWhateverTheyType( )
    {
        var s = On( );

        foreach ( var (symbol, mods) in new[]
                 {
                     (0x7bu, Modifiers.Ctrl), (0xff63u, Modifiers.None), (0xffb5u, Modifiers.None), (0xffe1u, Modifiers.None),
                     (( uint ) KeyCode.A, Modifiers.Super)
                 } )
        {
            s.Send( new KeyEvent( 0, ( KeyCode ) symbol, "", true, false, mods ) );
        }

        Assert.Equal( ["Ctrl+{", "Insert", "Num 5", "Super+A"], Labels( s ) );
    }

    [Fact]
    public void AHeldKeyKeepsShowingAfterAnotherChipAndWheelTurnsCountTheirSteps( )
    {
        var s = On( )
            .Key( TestKeys.F12 )
            .Press( 300, 300 )
            .Release( )
            .Key( TestKeys.F12, repeat: true );

        Assert.Equal( ["F12", "Left click", "F12"], Labels( s ) );

        var wheel = On( )
            .Scroll( 3 );

        Assert.Equal( ["Scroll ↑ ×3"], Labels( wheel ) );

        var touchpad = On( );
        foreach ( var _ in Enumerable.Range( 0, 10 ) )
        {
            touchpad.Scroll( -0.1f, source: ScrollSource.Finger );
        }

        Assert.Equal( ["Scroll ↓"], Labels( touchpad ) );
    }

    [Fact]
    public void ManyLongChipsOnANarrowOutputShowTheNewestThatFitOnIt( )
    {
        var s = Scenario.Start( new AppConfig { InputHud = new( ) { Enabled = true, MaxEntries = 12 } }, size: new( 400, 600 ) );

        foreach ( var key in new[] { "F1", "F2", "F3", "F4", "F5", "F6", "F7", "F8", "F9", "F10", "F11", "F12" } )
        {
            s.Key( "Ctrl+Alt+Shift+" + key );
        }

        var chips = s
            .App.Build( )
            .Where( node => node.Key.Owner.StartsWith( "input-hud:", StringComparison.Ordinal ) )
            .ToArray( );

        Assert.InRange( chips.Length, 1, 11 );
        Assert.All( chips, chip => Assert.InRange( chip.Bounds.Left, 0, 400 ) );
        Assert.All( chips, chip => Assert.InRange( chip.Bounds.Right, 0, 400 ) );
        Assert.Equal( "Ctrl+Shift+Alt+F12", (( ChipVisual ) chips[^1].Payload).Label );
    }

    [Fact]
    public void TheChipsStayClearOfAToolbarDockedAtTheBottom( )
    {
        var s = Scenario
            .Start( new AppConfig { InputHud = new( ) { Enabled = true }, Toolbar = new( ) { PositionY = 1 } } )
            .Key( TestKeys.F12 );

        var toolbar = s
            .App.Build( )
            .Where( node => node.Key.Owner.StartsWith( TestNodeNames.Toolbar, StringComparison.Ordinal ) )
            .Select( node => node.Bounds )
            .Aggregate( ( first, second ) => first.Union( second ) );

        var chip = s
            .App.Build( )
            .Single( node => node.Key.Owner.StartsWith( "input-hud:", StringComparison.Ordinal ) ).Bounds;

        Assert.True( chip.Bottom <= toolbar.Top || chip.Top >= toolbar.Bottom || chip.Right <= toolbar.Left || chip.Left >= toolbar.Right );
    }

    /// <summary>The HUD keeps passthrough's Draw clear, stepping aside if it cannot fit, and Draw still restores the overlay's input.</summary>
    [Theory]
    [InlineData( InputHudPosition.TopCenter, 800, 600, true )]
    [InlineData( InputHudPosition.TopLeft, 400, 600, true )]
    [InlineData( InputHudPosition.TopRight, 400, 600, true )]
    [InlineData( InputHudPosition.BottomCenter, 200, 90, true )]
    [InlineData( InputHudPosition.TopCenter, 200, 60, false )]
    [InlineData( InputHudPosition.BottomCenter, 200, 60, false )]
    public void TheHudKeepsPassthroughsDrawClearAndDrawStillRestoresInput( InputHudPosition position, int width, int height, bool shows )
    {
        var s = Scenario.Start( new AppConfig { InputHud = new( ) { Enabled = true, Position = position } }, size: new( width, height ) );
        s.App.PassthroughSupported = true;

        foreach ( var key in new[] { "F12", "F13", "F14", "F15" } )
        {
            s.Key( "Ctrl+Alt+Shift+" + key );
        }

        s.PressDefaultKey( CommandNames.TogglePassthrough, "F6" );

        Assert.True( s.App.Passthrough );
        var nodes = s.App.Build( );
        var control = Assert.IsType<Rect2>( s.App.InputArea );
        var chips = nodes
            .Where( node => node.Key.Owner.StartsWith( "input-hud:", StringComparison.Ordinal ) )
            .ToArray( );

        Assert.Equal( shows, chips.Length > 0 );
        Assert.All( chips, chip =>
        {
            Assert.False( chip.Bounds.Intersect( control ) is { Width: > 0, Height: > 0 } );
            Assert.InRange( chip.Bounds.Top, 0, height );
            Assert.InRange( chip.Bounds.Bottom, 0, height );
        } );

        var draw = nodes.Single( node => node.Key.Owner == "passthrough-chip:draw" ).Bounds;

        s
            .Press( draw.Center.X, draw.Center.Y )
            .Release( );

        Assert.True( s.App.Passthrough );
        Assert.Equal( DrawRequest.Sticky, s.App.State.Drawing.Requested );
        Assert.Null( s.App.InputArea );
    }

    [Fact]
    public void AReloadThatLowersTheMostTrimsTheChipsAndHidingForgetsThem( )
    {
        var config = new AppConfig { InputHud = new( ) { Enabled = true } };
        var s = Scenario
            .Start( config )
            .Key( TestKeys.F12 )
            .Key( TestKeys.F11 )
            .Key( "F10" );

        s.App.ApplyConfiguration( config with { InputHud = config.InputHud with { MaxEntries = 1 } } );

        Assert.Equal( ["F10"], Labels( s ) );
        s.App.Suspend( );
        Assert.Empty( Chips( s ) );
    }
}
