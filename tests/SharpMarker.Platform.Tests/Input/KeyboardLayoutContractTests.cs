using CsCheck;
using SharpMarker.Platform.Wayland;

namespace SharpMarker.Platform.Tests;

[Collection( "Native environment" )]
public sealed class KeyboardLayoutContractTests
{
    [Theory]
    [InlineData( "us", 7u, 1u, 1u, KeyCode.Digit6, Modifiers.Ctrl | Modifiers.Shift )]
    [InlineData( "gb", 40u, 1u, 0u, ( KeyCode ) '@', Modifiers.None )]
    [InlineData( "fr", 3u, 1u, 0u, KeyCode.Digit2, Modifiers.None )]
    [InlineData( "de", 44u, 0u, 1u, KeyCode.Y, Modifiers.Ctrl )]
    public void LayoutSymbolsSupplyTheUnmodifiedKeysym( string layout, uint key, uint shift, uint ctrl, KeyCode expected, Modifiers mods )
    {
        using var keyboard = new KeyboardLayout( Map( layout ) );
        keyboard.UpdateModifiers( shift | ctrl * 4, 0, 0, 0 );
        Assert.Equal( new( expected, mods ), keyboard.ResolveChord( key ) );
        Assert.True( keyboard.Repeats( key ) );
    }

    /// <summary>
    /// AZERTY types its digits with Shift. With Ctrl or Alt held the Shift stays in the chord, so Ctrl+Shift+1 goes to board 1 and never
    /// clears preset 1; alone, Shift and the key are the plain digit that applies a preset.
    /// </summary>
    [Theory]
    [InlineData( "fr", 2u, KeyCode.Digit1 )]
    [InlineData( "fr", 3u, KeyCode.Digit2 )]
    [InlineData( "fr", 4u, KeyCode.Digit3 )]
    [InlineData( "fr", 5u, KeyCode.Digit4 )]
    [InlineData( "fr", 6u, KeyCode.Digit5 )]
    [InlineData( "fr", 11u, KeyCode.Digit0 )]
    [InlineData( "be", 2u, KeyCode.Digit1 )]
    [InlineData( "be", 3u, KeyCode.Digit2 )]
    [InlineData( "be", 4u, KeyCode.Digit3 )]
    [InlineData( "be", 5u, KeyCode.Digit4 )]
    [InlineData( "be", 6u, KeyCode.Digit5 )]
    [InlineData( "be", 7u, KeyCode.Digit6 )]
    public void ADigitTypedWithShiftKeepsItsShiftWhenCtrlOrAltIsHeldToo( string layout, uint key, KeyCode digit )
    {
        const uint shift = 1;
        const uint ctrl = 4;
        const uint alt = 8;
        using var keyboard = new KeyboardLayout( Map( layout ) );

        keyboard.UpdateModifiers( shift | ctrl, 0, 0, 0 );
        Assert.Equal( new KeyChord( digit, Modifiers.Ctrl | Modifiers.Shift ), keyboard.ResolveChord( key ) );

        keyboard.UpdateModifiers( shift | alt, 0, 0, 0 );
        Assert.Equal( new KeyChord( digit, Modifiers.Alt | Modifiers.Shift ), keyboard.ResolveChord( key ) );

        keyboard.UpdateModifiers( shift, 0, 0, 0 );
        Assert.Equal( new KeyChord( digit, Modifiers.None ), keyboard.ResolveChord( key ) );
        Assert.Equal( (( char ) digit).ToString( ), keyboard.Text( key ) );
    }

    /// <summary>
    /// A shortcut's key on a layout without Latin letters is the one that the keymap's first Latin layout gives, or a US keyboard where
    /// the keymap has none. The text that the key types stays the active layout's.
    /// </summary>
    [Theory]
    [InlineData( "us+ru:2", 1u, 44u, 4u, KeyCode.Z, Modifiers.Ctrl, "" )]
    [InlineData( "us+ru:2", 1u, 44u, 5u, KeyCode.Z, Modifiers.Ctrl | Modifiers.Shift, "" )]
    [InlineData( "us+ru:2", 1u, 33u, 0u, KeyCode.F, Modifiers.None, "а" )]
    [InlineData( "us+ru:2", 1u, 33u, 1u, KeyCode.F, Modifiers.Shift, "А" )]
    [InlineData( "us+ru:2", 1u, 26u, 0u, KeyCode.LeftBracket, Modifiers.None, "х" )]
    [InlineData( "us+ru:2", 1u, 4u, 1u, KeyCode.Digit3, Modifiers.Shift, "№" )]
    [InlineData( "us+ru:2", 0u, 44u, 4u, KeyCode.Z, Modifiers.Ctrl, "" )]
    [InlineData( "ru+fr:2", 0u, 4u, 1u, KeyCode.Digit3, Modifiers.Shift, "№" )]
    [InlineData( "ru+fr:2", 0u, 30u, 0u, KeyCode.Q, Modifiers.None, "ф" )]
    [InlineData( "ru+gr:2+de:3", 1u, 21u, 4u, KeyCode.Z, Modifiers.Ctrl, "" )]
    [InlineData( "gr", 0u, 44u, 4u, KeyCode.Z, Modifiers.Ctrl, "ζ" )]
    [InlineData( "gr", 0u, 33u, 0u, KeyCode.F, Modifiers.None, "φ" )]
    [InlineData( "il", 0u, 44u, 4u, KeyCode.Z, Modifiers.Ctrl, "ז" )]
    [InlineData( "il", 0u, 33u, 0u, KeyCode.F, Modifiers.None, "כ" )]
    [InlineData( "fr", 0u, 3u, 0u, ( KeyCode ) 'é', Modifiers.None, "é" )]
    public void ShortcutsUseALatinLayoutWhereTheActiveOneTypesAnotherScript( string layouts, uint active, uint key, uint mask, KeyCode expected,
        Modifiers modifiers, string text )
    {
        using var keyboard = new KeyboardLayout( Map( layouts ) );
        keyboard.UpdateModifiers( mask, 0, 0, active );

        Assert.Equal( new KeyChord( expected, modifiers ), keyboard.ResolveChord( key ) );
        Assert.Equal( text, keyboard.Text( key ) );
    }

    /// <summary>The states kept to look keys up in other layouts never show in a later chord: a fresh keyboard resolves each press the same.</summary>
    [Theory]
    [InlineData( "us+ru:2" )]
    [InlineData( "ru+gr:2+fr:3" )]
    [InlineData( "il" )]
    public void ChordsDoNotDependOnThePressesBefore( string layouts )
    {
        const uint lastLetterRowKey = 53;
        uint[] masks = [0, 1, 2, 4, 5, 8, 9, 64];
        var mask = Gen.Int[0, masks.Length - 1].Select( index => masks[index] );
        var press = Gen.Select( Gen.UInt[2, lastLetterRowKey], mask, Gen.UInt[0, 2] );

        press.Array[1, 12].Sample( presses =>
        {
            using var warm = new KeyboardLayout( Map( layouts ) );
            foreach ( var (key, held, group) in presses )
            {
                warm.UpdateModifiers( held, 0, 0, group );
                using var fresh = new KeyboardLayout( Map( layouts ) );
                fresh.UpdateModifiers( held, 0, 0, group );

                Assert.Equal( fresh.ResolveChord( key ), warm.ResolveChord( key ) );
                Assert.Equal( fresh.Text( key ), warm.Text( key ) );
            }
        }, iter: 40 );
    }

    /// <summary>Super (Mod4) is a modifier of the chord, so a Super chord neither matches a plain binding nor shows without its Super.</summary>
    [Theory]
    [InlineData( 64u, Modifiers.Super )]
    [InlineData( 72u, Modifiers.Alt | Modifiers.Super )]
    public void SuperIsAModifierOfTheChord( uint mask, Modifiers expected )
    {
        using var keyboard = new KeyboardLayout( Map( "us" ) );
        keyboard.UpdateModifiers( mask, 0, 0, 0 );
        Assert.Equal( new KeyChord( KeyCode.A, expected ), keyboard.ResolveChord( 30 ) );
    }

    /// <summary>The display symbol is the keysym's character in any script, held modifiers included, or a dead key's accent.</summary>
    [Theory]
    [InlineData( "ru", 30u, 4u, "Ф" )]
    [InlineData( "de", 13u, 0u, "Dead ´" )]
    [InlineData( "us", 26u, 4u, "[" )]
    [InlineData( "us", 26u, 5u, "{" )]
    [InlineData( "us", 42u, 0u, null )]
    public void TheSymbolIsTheKeysCharacterInAnyScriptOrADeadKeysAccent( string layout, uint key, uint mask, string? expected )
    {
        using var keyboard = new KeyboardLayout( Map( layout ) );
        keyboard.UpdateModifiers( mask, 0, 0, 0 );
        Assert.Equal( expected, keyboard.Symbol( key ) );
    }

    /// <summary>Every dead keysym shows, by its accent where it has a common one.</summary>
    [Theory]
    [InlineData( 0xfe51u, "Dead ´" )]
    [InlineData( 0xfe8fu, "Dead key" )]
    [InlineData( 0xfe90u, "Dead _" )]
    [InlineData( 0xfe91u, "Dead key" )]
    [InlineData( 0xfe93u, "Dead key" )]
    [InlineData( 0xfe94u, null )]
    public void DeadKeysShowByTheirAccent( uint symbol, string? expected ) => Assert.Equal( expected, KeyboardLayout.DeadKey( symbol ) );

    [Theory]
    [InlineData( "us", 13u, KeyCode.Equal )]
    [InlineData( "gb", 13u, KeyCode.Equal )]
    [InlineData( "de", 27u, KeyCode.Equal )]
    [InlineData( "fr", 13u, KeyCode.Equal )]
    [InlineData( "us", 12u, KeyCode.Minus )]
    [InlineData( "gb", 12u, KeyCode.Minus )]
    [InlineData( "de", 53u, KeyCode.Minus )]
    [InlineData( "fr", 7u, KeyCode.Minus )]
    public void DefaultSizeShortcutsMatchTheLayoutsUnmodifiedPlusAndMinusKeys( string layout, uint key, KeyCode expected )
    {
        using var keyboard = new KeyboardLayout( Map( layout ) );
        keyboard.UpdateModifiers( 5, 0, 0, 0 );
        Assert.Equal( new KeyChord( expected, Modifiers.Ctrl | Modifiers.Shift ), keyboard.ResolveChord( key ) );
    }

    [Theory]
    [InlineData( 4u )]
    [InlineData( 5u )]
    public void AzertySizeNormalizationCurrentlyReservesTheSixKeyForMinus( uint mask )
    {
        using var keyboard = new KeyboardLayout( Map( "fr" ) );
        keyboard.UpdateModifiers( mask, 0, 0, 0 );
        Assert.Equal( KeyCode.Minus, keyboard.ResolveChord( 7 )
            .Key );
    }

    [Theory]
    [InlineData( 67u, KeyCode.F9 )]
    [InlineData( 68u, KeyCode.F10 )]
    [InlineData( 14u, KeyCode.Backspace )]
    public void ShiftStaysOnKeysItDoesNotChange( uint key, KeyCode expected )
    {
        using var keyboard = new KeyboardLayout( Map( "us" ) );
        keyboard.UpdateModifiers( 1, 0, 0, 0 );

        Assert.Equal( new KeyChord( expected, Modifiers.Shift ), keyboard.ResolveChord( key ) );
    }

    [Theory]
    [InlineData( 39u, ( KeyCode ) ':' )]
    [InlineData( 26u, ( KeyCode ) '{' )]
    public void ShiftThatTypesAnotherSymbolIsConsumed( uint key, KeyCode expected )
    {
        using var keyboard = new KeyboardLayout( Map( "us" ) );
        keyboard.UpdateModifiers( 5, 0, 0, 0 );

        Assert.Equal( new KeyChord( expected, Modifiers.Ctrl ), keyboard.ResolveChord( key ) );
    }

    [Fact]
    public void ShiftedQuestionMarkDoesNotMatchTheSlashShortcut( )
    {
        using var keyboard = new KeyboardLayout( Map( "us" ) );
        keyboard.UpdateModifiers( 1, 0, 0, 0 );
        Assert.NotEqual( KeyCode.Slash, keyboard.ResolveChord( 53 )
            .Key );
    }

    [Fact]
    public void FailedReplacementClosesTransferredDescriptorAndKeepsWorkingLayout( )
    {
        using var loader = new KeyboardLayoutLoader( );
        var bytes = System.Text.Encoding.UTF8.GetBytes( Map( "us" ) + '\0' );
        var fd = PosixInterop.CreateMemFd( "map-test", bytes.Length );
        using ( var borrowed = new Microsoft.Win32.SafeHandles.SafeFileHandle( fd, false ) )
        {
            RandomAccess.Write( borrowed, bytes, 0 );
        }

        Assert.True( loader.Load( 1, fd, ( uint ) bytes.Length )
            .Loaded );

        var original = loader.Current;
        var invalid = PosixInterop.CreateMemFd( "bad-map-test", 1 );
        Assert.False( loader.Load( 0, invalid, 1 )
            .Loaded );

        Assert.Same( original, loader.Current );
        Assert.Equal( -1, DescriptorFlags( invalid, 1 ) );
        Assert.Equal( 9, System.Runtime.InteropServices.Marshal.GetLastPInvokeError( ) );
    }

    [System.Runtime.InteropServices.DllImport( "libc", EntryPoint = "fcntl", SetLastError = true )]
    private static extern int DescriptorFlags( int descriptor, int command );

    internal static string Map( string layout ) => $$"""
                                                    xkb_keymap {
                                                        xkb_keycodes { include "evdev+aliases(qwerty)" };
                                                        xkb_types { include "complete" };
                                                        xkb_compatibility { include "complete" };
                                                        xkb_symbols { include "pc+{{layout}}+inet(evdev)" };
                                                    };
                                                    """;
}
