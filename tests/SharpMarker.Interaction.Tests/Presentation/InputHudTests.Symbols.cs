using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class InputHudTests
{
    /// <summary>A key with a keysym of another script, or a dead key, shows by the symbol the platform resolved; typed, it shows nothing.</summary>
    [Fact]
    public void KeysOfOtherScriptsAndDeadKeysShowByTheirSymbol( )
    {
        var s = On( );

        s.Send( new KeyEvent( 0, ( KeyCode ) 0x06c6, "", true, false, Modifiers.Ctrl ) { Symbol = "Ф" } );
        s.Send( new KeyEvent( 0, ( KeyCode ) 0xfe51, "", true, false, Modifiers.None ) { Symbol = "Dead ´" } );

        Assert.Equal( ["Ctrl+Ф", "Dead ´"], Labels( s ) );

        var typing = On( )
            .Command( CommandNames.EnterTextMode )
            .Press( 300, 300 )
            .Release( );

        var before = Labels( typing ).Length;

        typing.Send( new KeyEvent( 0, ( KeyCode ) 0x06c6, "ф", true, false, Modifiers.None ) { Symbol = "Ф" } );
        Assert.Equal( before, Labels( typing )
            .Length );
    }

    [Theory]
    [InlineData( 300, 10_000 )]
    [InlineData( 10_000, 300 )]
    public void ADisplayTimeReloadedWhileAChipShowsDecidesItsFadeAndTheLoopFollowsIt( int before, int after )
    {
        var config = Scenario.StillToolbar( new AppConfig { InputHud = new( ) { Enabled = true, DisplayMs = before } } );
        var s = Scenario
            .Start( config )
            .Key( TestKeys.F12 );

        s.App.ApplyConfiguration( config with { InputHud = config.InputHud with { DisplayMs = after } } );
        var waited = 0;
        var steps = 0;
        while ( s.App.NextDelay( ) is { } delay && steps < 400 )
        {
            var wait = ( int ) Math.Ceiling( delay.TotalMilliseconds );
            Assert.True( wait > 0 || steps == 0, "A deadline the loop has reached must move on" );
            s.Advance( Math.Max( 1, wait ) );
            waited += Math.Max( 1, wait );
            steps++;
        }

        Assert.Empty( Chips( s ) );
        Assert.InRange( waited, after + FadeMs, after + FadeMs + 40 );
    }

    [Fact]
    public void TheChipsStayClearOfTheToolbarOnAShortOutput( )
    {
        var s = Scenario
            .Start( new AppConfig { InputHud = new( ) { Enabled = true } }, size: new( 800, 170 ) )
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
        Assert.InRange( chip.Bottom, 0, 170 );
    }

    [Theory]
    [InlineData( new[] { 1f }, "Scroll ↑" )]
    [InlineData( new[] { 0.5f, 0.5f }, "Scroll ↑" )]
    [InlineData( new[] { 0.25f, 0.25f, 0.25f, 0.25f }, "Scroll ↑" )]
    [InlineData( new[] { 3f }, "Scroll ↑ ×3" )]
    [InlineData( new[] { 1f, 0.5f, 0.5f, 1f }, "Scroll ↑ ×3" )]
    public void WheelChipsCountNotchesHoweverTheyAreSplit( float[] packets, string label )
    {
        var s = On( );

        foreach ( var steps in packets )
        {
            s.Scroll( steps );
        }

        Assert.Equal( [label], Labels( s ) );
    }

    /// <summary>A tool change that grows the toolbar moves the chips below it in the very next frame, not one frame late.</summary>
    [Fact]
    public void AToolbarGrownByAToolChangeIsClearedInTheNextFrame( )
    {
        var s = On( new( ) { Position = InputHudPosition.TopCenter } )
            .Command( CommandNames.EnterSelectMode );

        s.App.Build( );
        s.Key( TestKeys.F12 );
        s.App.Build( );

        s.Command( CommandNames.EnterPenMode );

        var nodes = s.App.Build( );
        var toolbar = nodes
            .Where( node => node.Key.Owner.StartsWith( TestNodeNames.Toolbar, StringComparison.Ordinal ) )
            .Select( node => node.Bounds )
            .Aggregate( ( first, second ) => first.Union( second ) );

        var chip = nodes.Single( node => node.Key.Owner.StartsWith( "input-hud:", StringComparison.Ordinal ) ).Bounds;

        Assert.True( chip.Top >= toolbar.Bottom || chip.Bottom <= toolbar.Top );
    }

    [Fact]
    public void TheKeypadFiveWithNumLockOffShowsAsBegin( )
    {
        var s = On( );

        s.Send( new KeyEvent( 0, ( KeyCode ) 0xff9d, "", true, false, Modifiers.None ) );

        Assert.Equal( ["Begin"], Labels( s ) );
    }

    /// <summary>The input HUD shows a side button as it shows any button, with the modifiers held, bound or not.</summary>
    [Theory]
    [InlineData( MouseButton.Back, "Back button" )]
    [InlineData( MouseButton.Forward, "Forward button" )]
    [InlineData( MouseButton.Extra1, "Extra 1 button" )]
    [InlineData( MouseButton.Extra2, "Extra 2 button" )]
    [InlineData( MouseButton.Extra3, "Extra 3 button" )]
    [InlineData( MouseButton.Extra4, "Extra 4 button" )]
    [InlineData( MouseButton.StylusPrimary, "Stylus Primary button" )]
    [InlineData( MouseButton.StylusSecondary, "Stylus Secondary button" )]
    public void ASideButtonShowsAsAChip( MouseButton button, string label )
    {
        var s = On( )
            .Press( 300, 300, Modifiers.Ctrl, button )
            .Release( Modifiers.Ctrl, button );

        Assert.Equal( ["Ctrl+" + label], Labels( s ) );
    }

    private static Scenario On( InputHudConfig? hud = null ) =>
        Scenario.Start( Scenario.StillToolbar( new AppConfig { InputHud = (hud ?? new( )) with { Enabled = true } } ) );

    private static ChipVisual[] Chips( Scenario s ) =>
    [
        .. s
            .App.Build( )
            .Where( node => node.Key.Owner.StartsWith( "input-hud:", StringComparison.Ordinal ) )
            .Select( node => node.Payload )
            .OfType<ChipVisual>( )
    ];

    private static string[] Labels( Scenario s ) =>
    [
        .. Chips( s )
            .Select( chip => chip.Label )
    ];
}
