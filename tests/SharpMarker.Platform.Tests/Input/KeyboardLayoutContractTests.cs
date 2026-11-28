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

    private static string Map( string layout ) => $$"""
                                                    xkb_keymap {
                                                        xkb_keycodes { include "evdev+aliases(qwerty)" };
                                                        xkb_types { include "complete" };
                                                        xkb_compatibility { include "complete" };
                                                        xkb_symbols { include "pc+{{layout}}+inet(evdev)" };
                                                    };
                                                    """;
}
