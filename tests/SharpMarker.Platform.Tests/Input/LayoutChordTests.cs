using SharpMarker.Config;
using SharpMarker.Interaction.Input;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

/// <summary>The overlay's keymap gives every press of the shared table the keysyms and the shortcut that the table names.</summary>
public sealed class LayoutChordTests
{
    public static TheoryData<int> Rows => [.. Enumerable.Range( 0, LayoutChords.All.Count )];

    [Theory]
    [MemberData( nameof( Rows ) )]
    public void TheOverlayResolvesThePressToTheTablesShortcut( int index )
    {
        var row = LayoutChords.All[index];
        using var keyboard = new KeyboardLayout( KeyboardLayoutContractTests.Map( row.Layouts ) );
        keyboard.UpdateModifiers( Mask( row.Modifiers ), 0, 0, row.Active );

        var press = keyboard.ActivePress( row.EvdevKey );
        Assert.Equal( (row.Keysym, row.Unshifted), (press.Symbol, press.Unshifted) );

        var chord = keyboard.ResolveChord( row.EvdevKey );
        if ( row.Shortcut is null )
        {
            Assert.Null( ShortcutChordRule.NameOf( ( uint ) chord.Key ) );

            return;
        }

        Assert.True( KeyChordParser.TryParse( row.Shortcut, out var parsed, out _ ) );
        Assert.Equal( parsed.Chord, chord );
    }

    private static uint Mask( BindingModifiers modifiers )
    {
        const uint shift = 1;
        const uint ctrl = 4;
        var mask = modifiers.HasFlag( BindingModifiers.Shift ) ? shift : 0;

        return modifiers.HasFlag( BindingModifiers.Ctrl ) ? mask | ctrl : mask;
    }
}
