using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class KeysAndTimeTests
{
    [Fact]
    public void DeliveredFunctionKeysExecuteTheirExplicitBindingsThroughTheRealRouter( )
    {
        for ( var number = 1; number <= 24; number++ )
        {
            var config = new AppConfig( );
            config = config with { Keybindings = config.Keybindings.SetItem( new( "tool.rectangle" ), ["Ctrl+F" + number] ) };
            var scenario = Scenario.Start( config: config );
            var chord = KeyChord.ResolveKeysym( ( uint ) (0xffbd + number), Modifiers.Ctrl );
            var outcome = scenario.App.Handle( new KeyEvent( 100, chord.Key, "", true, false, chord.Modifiers ) );
            Assert.True( outcome.Handled );
            Assert.Equal( Tool.Rectangle, scenario.Session.Tools.CurrentTool );
        }
    }

    [Fact]
    public void EveryFunctionKeyDeliveredAsAKeysymMatchesItsConfiguredChord( )
    {
        for ( var number = 1; number <= 24; number++ )
        {
            Assert.True( KeyChordParser.TryParse( "Ctrl+F" + number, out var parsed, out var error ), error );
            var resolved = KeyChord.ResolveKeysym( ( uint ) (0xffbd + number), Modifiers.Ctrl, false );
            var input = new KeyEvent( 100, resolved.Key, "", true, false, resolved.Modifiers );
            Assert.True( parsed.Chord.Matches( input ), "F" + number + " must match the compositor's canonical keysym." );
        }
    }

    [Theory]
    [InlineData( "control+shift+z", KeyCode.Z, Modifiers.Ctrl | Modifiers.Shift, "Ctrl+Shift+Z" )]
    [InlineData( "Ctrl++", KeyCode.Equal, Modifiers.Ctrl | Modifiers.Shift, "Ctrl++" )]
    [InlineData( "+", KeyCode.Equal, Modifiers.Shift, "+" )]
    [InlineData( "_", KeyCode.Minus, Modifiers.Shift, "_" )]
    [InlineData( "option+return", KeyCode.Enter, Modifiers.Alt, "Alt+Enter" )]
    [InlineData( " Up ", KeyCode.ArrowUp, Modifiers.None, "ArrowUp" )]
    [InlineData( "Shift+F9", KeyCode.F9, Modifiers.Shift, "Shift+F9" )]
    [InlineData( "Ctrl+Ctrl+Q", KeyCode.Q, Modifiers.Ctrl, "Ctrl+Q" )]
    public void GrammarPreservesLegacyAliasesAndImpliedShift( string input, KeyCode key, Modifiers mods, string display )
    {
        Assert.True( KeyChordParser.TryParse( input, out var parsed, out var error ), error );
        Assert.Equal( new( key, mods ), parsed.Chord );
        Assert.Equal( display, parsed.Display );
    }

    [Theory]
    [InlineData( "" )]
    [InlineData( "Ctrl" )]
    [InlineData( "Ctrl+Q+W" )]
    [InlineData( "Super+Q" )]
    [InlineData( "F0" )]
    [InlineData( "F25" )]
    [InlineData( "Unknown" )]
    public void InvalidAndHistoricallyUnsupportedChordsHaveADiagnostic( string input )
    {
        Assert.False( KeyChordParser.TryParse( input, out _, out var error ) );
        Assert.False( string.IsNullOrWhiteSpace( error ) );
    }

    [Theory]
    [InlineData( 0xff1bu, "Escape", Modifiers.None, false )]
    [InlineData( 0x20u, "Space", Modifiers.None, false )]
    [InlineData( 0xff67u, "Menu", Modifiers.None, false )]
    [InlineData( 0xff8du, "Enter", Modifiers.None, false )]
    [InlineData( 0xfe20u, "Shift+Tab", Modifiers.Shift, false )]
    [InlineData( 0x44u, "Ctrl+Shift+D", Modifiers.Ctrl | Modifiers.Shift, false )]
    [InlineData( 0x2bu, "Ctrl++", Modifiers.Ctrl, false )]
    [InlineData( 0x2du, "Ctrl+-", Modifiers.Ctrl | Modifiers.Shift, true )]
    public void ResolvedSymbolsMatchConfiguredChordsWithoutAnEvdevFallback( uint keysym, string input, Modifiers mods, bool shiftConsumed )
    {
        Assert.True( KeyChordParser.TryParse( input, out var parsed, out _ ) );
        var resolved = KeyChord.ResolveKeysym( keysym, mods, shiftConsumed );
        var pressed = new KeyEvent( 100, resolved.Key, "", true, false, resolved.Modifiers );
        Assert.True( parsed.Chord.Matches( pressed ) );
        Assert.False( parsed.Chord.Matches( pressed with { Pressed = false } ) );
        Assert.False( parsed.Chord.Matches( pressed with { Repeat = true } ) );
        Assert.True( parsed.Chord.Matches( pressed with { Repeat = true }, repeatable: true ) );
        Assert.False( parsed.Chord.Matches( pressed with { Mods = resolved.Modifiers | Modifiers.Super } ) );
    }

    [Theory]
    [InlineData( '&', '6' )]
    public void ControlShiftDigitUsesResolvedOrUnmodifiedLayoutSymbol( char symbol, char unmodified )
    {
        var chord = KeyChord.ResolveKeysym( symbol, Modifiers.Ctrl | Modifiers.Shift, shiftConsumed: true, unmodifiedKeysym: unmodified );
        Assert.Equal( new KeyChord( KeyCode.Digit6, Modifiers.Ctrl | Modifiers.Shift ), chord );
    }

    [Fact]
    public void DeadlinesAggregateUsingTheInjectedMonotonicFrequencyAndNoWallClock( )
    {
        var time = MonotonicTime( );
        var clock = new InteractionClock( time );
        var later = clock.After( TimeSpan.FromMilliseconds( 800 ) );
        var sooner = clock.After( TimeSpan.FromMilliseconds( 50 ) );
        Assert.Equal( TimeSpan.FromMilliseconds( 50 ), clock.NextDelay( [null, later, sooner] ) );
        Assert.Null( clock.NextDelay( [null, null] ) );

        time.Timestamp += 100;
        Assert.Equal( TimeSpan.Zero, clock.NextDelay( [sooner, later] ) );
        Assert.Equal( TimeSpan.FromMilliseconds( 700 ), clock.NextDelay( [later] ) );
        Assert.Equal( TimeSpan.FromMilliseconds( 100 ), clock.Elapsed( 1000, clock.Timestamp ) );
    }

    [Fact]
    public void DeadlinesRoundUpSubTickDurationsAndSaturateWithoutOverflow( )
    {
        var time = MonotonicTime( timestamp: 1, frequency: 7 );
        var clock = new InteractionClock( time );
        Assert.Equal( 2, clock.After( TimeSpan.FromMilliseconds( 1 ) ) );
        Assert.Equal( 1, clock.After( TimeSpan.Zero ) );
        Assert.Throws<ArgumentOutOfRangeException>( ( ) => clock.After( TimeSpan.FromTicks( -1 ) ) );

        time.Timestamp = long.MaxValue - 1;
        Assert.Equal( long.MaxValue, clock.After( TimeSpan.MaxValue ) );
    }

    [Fact]
    public void PollTimeoutsRoundUpAndClampVeryDistantDeadlines( )
    {
        var time = MonotonicTime( timestamp: 1, frequency: 7 );
        var clock = new InteractionClock( time );
        Assert.Equal( TimeSpan.FromTicks( 1_428_572 ), clock.NextDelay( [2] ) );
        Assert.Equal( TimeSpan.MaxValue, clock.NextDelay( [long.MaxValue] ) );
    }

    private static ManualTimeProvider MonotonicTime( long timestamp = 1000, long frequency = 1000 )
    {
        var time = new ManualTimeProvider( timestamp: timestamp, frequency: frequency );
        time.OnUtcNow = static ( ) =>
        {
            throw new InvalidOperationException( "Interaction must not use wall time." );
        };

        return time;
    }
}
