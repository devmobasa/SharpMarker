using Avalonia.Input;

namespace SharpMarker.Configurator.Tests;

public sealed class KeyChordsTests
{
    [Theory]
    [InlineData( Key.K, KeyModifiers.Control, "Ctrl+K" )]
    [InlineData( Key.V, KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Shift, "Ctrl+Shift+Alt+V" )]
    [InlineData( Key.D7, KeyModifiers.None, "7" )]
    [InlineData( Key.F9, KeyModifiers.Shift, "Shift+F9" )]
    [InlineData( Key.Up, KeyModifiers.None, "ArrowUp" )]
    [InlineData( Key.PageDown, KeyModifiers.None, "PageDown" )]
    [InlineData( Key.Home, KeyModifiers.None, "Home" )]
    [InlineData( Key.End, KeyModifiers.Control, "Ctrl+End" )]
    [InlineData( Key.OemMinus, KeyModifiers.Control, "Ctrl+-" )]
    [InlineData( Key.OemPlus, KeyModifiers.Control | KeyModifiers.Shift, "Ctrl+Shift+=" )]
    [InlineData( Key.Escape, KeyModifiers.Shift, "Shift+Escape" )]
    public void APressBecomesTheChordTheBindingSyntaxDisplays( Key key, KeyModifiers modifiers, string chord )
    {
        Assert.True( KeyChords.TryFormat( key, modifiers, out var formatted, out var error ) );
        Assert.Equal( chord, formatted );
        Assert.Null( error );
        Assert.True( SharpMarker.Config.KeybindingSyntax.TryParse( formatted, out _, out _ ) );
    }

    [Theory]
    [InlineData( Key.K, KeyModifiers.Meta, "Super cannot be part of a binding" )]
    [InlineData( Key.Insert, KeyModifiers.None, "Insert cannot be bound" )]
    public void KeysTheSyntaxCannotBindAreRefusedWithAReason( Key key, KeyModifiers modifiers, string reason )
    {
        Assert.False( KeyChords.TryFormat( key, modifiers, out var chord, out var error ) );
        Assert.Empty( chord );
        Assert.Equal( reason, ConfiguratorText.English.Keybindings.Problem( error! ) );
    }

    /// <summary>
    /// The overlay matches the character a press types with Shift consumed: Ctrl+Shift+; on a US layout arrives as Ctrl and a
    /// colon, which no binding can name, so recording refuses the chord instead of storing one that never triggers.
    /// </summary>
    [Theory]
    [InlineData( Key.OemSemicolon, KeyModifiers.Control | KeyModifiers.Shift, ";" )]
    [InlineData( Key.OemOpenBrackets, KeyModifiers.Control | KeyModifiers.Shift, "[" )]
    [InlineData( Key.OemQuestion, KeyModifiers.Control | KeyModifiers.Shift, "/" )]
    [InlineData( Key.OemComma, KeyModifiers.Shift, "," )]
    [InlineData( Key.OemPipe, KeyModifiers.Shift | KeyModifiers.Alt, "\\" )]
    public void AShiftedSymbolTheOverlayCannotMatchIsRefused( Key key, KeyModifiers modifiers, string symbol )
    {
        Assert.False( KeyChords.TryFormat( key, modifiers, out var chord, out var error ) );
        Assert.Empty( chord );
        Assert.Equal( "Shift turns " + symbol + " into another character, so the shortcut would never trigger",
            ConfiguratorText.English.Keybindings.Problem( error! ) );
    }

    [Theory]
    [InlineData( Key.OemPlus, KeyModifiers.Control | KeyModifiers.Shift, "Ctrl+Shift+=" )]
    [InlineData( Key.OemPlus, KeyModifiers.Shift, "Shift+=" )]
    [InlineData( Key.OemMinus, KeyModifiers.Control | KeyModifiers.Shift, "Ctrl+Shift+-" )]
    [InlineData( Key.D, KeyModifiers.Control | KeyModifiers.Shift, "Ctrl+Shift+D" )]
    [InlineData( Key.E, KeyModifiers.Shift, "Shift+E" )]
    [InlineData( Key.Q, KeyModifiers.None, "Q" )]
    [InlineData( Key.D6, KeyModifiers.Control | KeyModifiers.Shift, "Ctrl+Shift+6" )]
    [InlineData( Key.OemSemicolon, KeyModifiers.Control, "Ctrl+;" )]
    [InlineData( Key.OemQuestion, KeyModifiers.None, "/" )]
    public void ShiftIsKeptWhereTheOverlayStillMatchesIt( Key key, KeyModifiers modifiers, string expected )
    {
        Assert.True( KeyChords.TryFormat( key, modifiers, out var chord, out var error ) );
        Assert.Equal( expected, chord );
        Assert.Null( error );
    }

    [Theory]
    [InlineData( Key.LeftCtrl )]
    [InlineData( Key.RightShift )]
    [InlineData( Key.LeftAlt )]
    [InlineData( Key.LWin )]
    public void ModifiersAloneWaitForAKey( Key key ) => Assert.True( KeyChords.IsModifier( key ) );

    [Theory]
    [InlineData( PointerUpdateKind.XButton1Pressed, "MouseBack" )]
    [InlineData( PointerUpdateKind.XButton2Pressed, "MouseForward" )]
    public void TheMouseSideButtonsAreNamedAsTheSyntaxNamesThem( PointerUpdateKind kind, string token ) => Assert.Equal( token, KeyChords.MouseToken( kind ) );

    [Theory]
    [InlineData( PointerUpdateKind.LeftButtonPressed )]
    [InlineData( PointerUpdateKind.RightButtonPressed )]
    [InlineData( PointerUpdateKind.MiddleButtonPressed )]
    [InlineData( PointerUpdateKind.XButton1Released )]
    [InlineData( PointerUpdateKind.Other )]
    public void TheOtherButtonsAreNotRecorded( PointerUpdateKind kind ) => Assert.Null( KeyChords.MouseToken( kind ) );

    /// <summary>A recorded button is kept in its canonical spelling, which reads back; the label with spaces would not.</summary>
    [Theory]
    [InlineData( "MouseBack", KeyModifiers.None, "MouseBack" )]
    [InlineData( "MouseForward", KeyModifiers.Control, "Ctrl+MouseForward" )]
    [InlineData( "MouseBack", KeyModifiers.Control | KeyModifiers.Alt | KeyModifiers.Shift, "Ctrl+Shift+Alt+MouseBack" )]
    public void AButtonPressBecomesTheChordTheFileKeeps( string token, KeyModifiers modifiers, string expected )
    {
        Assert.True( KeyChords.TryFormatMouse( token, modifiers, out var chord, out var error ) );
        Assert.Equal( expected, chord );
        Assert.Null( error );
        Assert.True( SharpMarker.Config.KeybindingSyntax.TryParse( chord, out _, out _ ) );
    }

    [Fact]
    public void AButtonWithSuperIsRefused( )
    {
        Assert.False( KeyChords.TryFormatMouse( "MouseBack", KeyModifiers.Meta, out var chord, out var error ) );
        Assert.Empty( chord );
        Assert.Equal( "Super cannot be part of a binding", ConfiguratorText.English.Keybindings.Problem( error! ) );
    }
}
