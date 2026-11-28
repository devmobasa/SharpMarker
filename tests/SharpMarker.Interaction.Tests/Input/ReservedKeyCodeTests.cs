using SharpMarker.Config;

namespace SharpMarker.Interaction.Tests;

/// <summary>The side mouse buttons are key codes above every keysym XKB can produce, so no key can ever be taken for one.</summary>
public sealed class ReservedKeyCodeTests
{
    private const uint SampleStep = 0x10001;

    /// <summary>Every reserved name is a KeyCode of the same name, inside the reserved range, so a parsed binding reads back as the button.</summary>
    [Fact]
    public void EveryButtonNameIsAReservedKeyCodeOfTheSameName( )
    {
        foreach ( var name in MouseButtonNames.All )
        {
            Assert.True( Enum.TryParse<KeyCode>( name, out var key ) );
            Assert.True( Enum.IsDefined( key ) );
            Assert.True( ReservedKeyCodes.IsReserved( key ) );
        }

        Assert.Equal( MouseButtonNames.All.Count, Enum.GetValues<KeyCode>( )
            .Count( ReservedKeyCodes.IsReserved ) );
    }

    [Fact]
    public void TheReservedRangeLiesAboveEveryKeysym( )
    {
        Assert.Equal( 0xf0000000u, ReservedKeyCodes.First );
        Assert.Equal( 0x1fffffffu, ReservedKeyCodes.MaximumKeysym );
        Assert.True( ReservedKeyCodes.First > ReservedKeyCodes.MaximumKeysym );
        Assert.Equal( 0x0110ffffu, 0x01000000u + 0x10ffff );
    }

    /// <summary>A keysym the platform reports, however large, never resolves to a reserved code; every key that has a name is below the range.</summary>
    [Fact]
    public void ResolveKeysymNeverProducesAReservedKeyCode( )
    {
        for ( var keysym = 0u; keysym <= ReservedKeyCodes.MaximumKeysym; keysym += SampleStep )
        {
            Assert.False( ReservedKeyCodes.IsReserved( KeyChord.ResolveKeysym( keysym, Modifiers.None ).Key ) );
        }

        Assert.False( ReservedKeyCodes.IsReserved( KeyChord.ResolveKeysym( ReservedKeyCodes.MaximumKeysym, Modifiers.None ).Key ) );
        foreach ( var key in Enum.GetValues<KeyCode>( ) )
        {
            var resolved = KeyChord.ResolveKeysym( ( uint ) key, Modifiers.Ctrl, shiftConsumed: true, ( uint ) key );
            Assert.Equal( ReservedKeyCodes.IsReserved( key ) ? KeyCode.None : key, resolved.Key );
        }

        for ( var offset = 0u; offset < 0x100; offset++ )
        {
            Assert.Equal( KeyCode.None, KeyChord.ResolveKeysym( ReservedKeyCodes.First + offset, Modifiers.Shift ).Key );
            Assert.Equal( KeyCode.None, KeyChord.ResolveKeysym( uint.MaxValue - offset, Modifiers.None, unmodifiedKeysym: ReservedKeyCodes.First ).Key );
        }
    }
}
