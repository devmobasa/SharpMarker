using Avalonia.Input;
using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Configurator.Tests;

/// <summary>The recorder names every press of the shared table as the overlay matches it, and refuses those that no binding can name.</summary>
public sealed class LayoutChordRecordingTests
{
    public static TheoryData<int> Rows => [.. Enumerable.Range( 0, LayoutChords.All.Count )];

    [Theory]
    [MemberData( nameof( Rows ) )]
    public void TheRecorderNamesThePressAsTheTableDoes( int index )
    {
        var row = LayoutChords.All[index];
        var key = row.LatinKey is null ? Key.None : Enum.Parse<Key>( row.LatinKey );

        var recorded = KeyChords.TryFormat( key, Held( row.Modifiers ), new PressedSymbols( row.Keysym, row.Unshifted ), out var chord, out var error );

        Assert.Equal( row.Shortcut is not null, recorded );
        Assert.Equal( row.Shortcut ?? "", chord );
        Assert.Equal( row.Shortcut is null, error is not null );
    }

    private static KeyModifiers Held( BindingModifiers modifiers )
    {
        var held = modifiers.HasFlag( BindingModifiers.Ctrl ) ? KeyModifiers.Control : KeyModifiers.None;

        return modifiers.HasFlag( BindingModifiers.Shift ) ? held | KeyModifiers.Shift : held;
    }

    [Theory]
    [InlineData( Key.Escape, KeyModifiers.Shift, 0xff1bu, 0xff1bu, "Shift+Escape" )]
    [InlineData( Key.F9, KeyModifiers.Shift, 0xffc6u, 0xffc6u, "Shift+F9" )]
    [InlineData( Key.Tab, KeyModifiers.Control | KeyModifiers.Shift, 0xfe20u, 0xff09u, "Ctrl+Shift+Tab" )]
    [InlineData( Key.Up, KeyModifiers.Control, 0xff52u, 0xff52u, "Ctrl+ArrowUp" )]
    [InlineData( Key.Enter, KeyModifiers.None, 0xff8du, 0xff8du, "Enter" )]
    [InlineData( Key.K, KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Shift, 0x4bu, 0x6bu, "Ctrl+Shift+Alt+K" )]
    public void KeysThatTypeNothingAndLettersKeepTheirShift( Key key, KeyModifiers modifiers, uint keysym, uint unshifted, string expected )
    {
        Assert.True( KeyChords.TryFormat( key, modifiers, new PressedSymbols( keysym, unshifted ), out var chord, out _ ) );
        Assert.Equal( expected, chord );
    }

    [Theory]
    [InlineData( Key.D2, KeyModifiers.None, 0xe9u, 0xe9u, "é cannot be bound" )]
    [InlineData( Key.NumPad1, KeyModifiers.None, 0xffb1u, 0xffb1u, "NumPad1 cannot be bound" )]
    [InlineData( Key.OemQuotes, KeyModifiers.Shift, 0x40u, 0x27u, "Shift turns ' into another character, so the shortcut would never trigger" )]
    [InlineData( Key.K, KeyModifiers.Meta, 0x6bu, 0x6bu, "Super cannot be part of a binding" )]
    public void ARefusalSaysWhy( Key key, KeyModifiers modifiers, uint keysym, uint unshifted, string reason )
    {
        Assert.False( KeyChords.TryFormat( key, modifiers, new PressedSymbols( keysym, unshifted ), out var chord, out var error ) );
        Assert.Empty( chord );
        Assert.Equal( reason, ConfiguratorText.English.Keybindings.Problem( error! ) );
    }

    /// <summary>Only an X11 window reports keysyms; elsewhere the recorder follows the key's name.</summary>
    [Fact]
    public void APressWithoutPlatformSymbolsHasNone( ) => Assert.Null( PressedSymbols.Read( new KeyEventArgs { Key = Key.A } ) );
}
