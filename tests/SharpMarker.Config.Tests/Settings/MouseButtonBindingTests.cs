namespace SharpMarker.Config.Tests;

/// <summary>The side mouse buttons in the shortcut syntax: Wayscriber's names, their labels, and the buttons that cannot be bound.</summary>
public sealed class MouseButtonBindingTests
{
    [Theory]
    [InlineData( "MouseBack", "MouseBack", "Mouse Back" )]
    [InlineData( "MouseForward", "MouseForward", "Mouse Forward" )]
    [InlineData( "MouseExtra1", "MouseExtra1", "Mouse Extra 1" )]
    [InlineData( "MouseExtra2", "MouseExtra2", "Mouse Extra 2" )]
    [InlineData( "MouseExtra3", "MouseExtra3", "Mouse Extra 3" )]
    [InlineData( "MouseExtra4", "MouseExtra4", "Mouse Extra 4" )]
    [InlineData( "StylusPrimary", "StylusPrimary", "Stylus Primary" )]
    [InlineData( "stylussecondary", "StylusSecondary", "Stylus Secondary" )]
    [InlineData( "mouseback", "MouseBack", "Mouse Back" )]
    [InlineData( "MOUSEFORWARD", "MouseForward", "Mouse Forward" )]
    [InlineData( "mouseExtra3", "MouseExtra3", "Mouse Extra 3" )]
    public void ANameParsesToItsCanonicalSpellingAndLabel( string text, string key, string label )
    {
        Assert.True( KeybindingSyntax.TryParse( text, out var parsed, out var error ), error );

        Assert.Equal( new BindingChord( key, BindingModifiers.None ), parsed.Chord );
        Assert.Equal( key, parsed.Display );
        Assert.Equal( label, parsed.Label );
    }

    [Theory]
    [InlineData( "Ctrl+MouseBack", "MouseBack", BindingModifiers.Ctrl, "Ctrl+Mouse Back" )]
    [InlineData( "Ctrl+stylussecondary", "StylusSecondary", BindingModifiers.Ctrl, "Ctrl+Stylus Secondary" )]
    [InlineData( "shift+alt+mouseforward", "MouseForward", BindingModifiers.Shift | BindingModifiers.Alt, "Shift+Alt+Mouse Forward" )]
    [InlineData( "Alt+Ctrl+Shift+MouseExtra4", "MouseExtra4", BindingModifiers.Ctrl | BindingModifiers.Shift | BindingModifiers.Alt,
        "Ctrl+Shift+Alt+Mouse Extra 4" )]
    public void ANameTakesCtrlShiftAndAlt( string text, string key, BindingModifiers modifiers, string label )
    {
        Assert.True( KeybindingSyntax.TryParse( text, out var parsed, out var error ), error );

        Assert.Equal( new BindingChord( key, modifiers ), parsed.Chord );
        Assert.Equal( label, parsed.Label );
        Assert.Equal( label.Replace( " ", "" ), parsed.Display );
    }

    /// <summary>The canonical spelling and the display label are written and read back, so the file keeps what the editor shows.</summary>
    [Fact]
    public void TheCanonicalSpellingReadsBackAsTheSameChord( )
    {
        foreach ( var name in MouseButtonNames.All )
        {
            Assert.True( KeybindingSyntax.TryParse( "Ctrl+" + name, out var parsed, out _ ) );
            Assert.True( KeybindingSyntax.TryParse( "Ctrl+" + parsed.Chord.Key, out var again, out _ ) );
            Assert.Equal( parsed, again );
        }

        Assert.Equal( ["MouseBack", "MouseForward", "MouseExtra1", "MouseExtra2", "MouseExtra3", "MouseExtra4", "StylusPrimary", "StylusSecondary"],
            MouseButtonNames.All );
    }

    [Theory]
    [InlineData( "MouseLeft" )]
    [InlineData( "MouseRight" )]
    [InlineData( "MouseMiddle" )]
    [InlineData( "mouseleft" )]
    [InlineData( "Ctrl+MouseRight" )]
    [InlineData( "Shift+MOUSEMIDDLE" )]
    public void TheLeftRightAndMiddleButtonsAreRefusedWithAClearMessage( string text )
    {
        Assert.False( KeybindingSyntax.TryParse( text, out _, out var error ) );

        Assert.Equal( "The left, right and middle buttons draw and click; bind a side button instead", error );
    }

    [Theory]
    [InlineData( "MouseExtra5", "MouseExtra5" )]
    [InlineData( "MouseExtra0", "MouseExtra0" )]
    [InlineData( "MouseThumb", "MouseThumb" )]
    [InlineData( "Mouse Back", "Mouse Back" )]
    public void UnknownButtonNamesAreUnsupportedKeys( string text, string token )
    {
        Assert.False( KeybindingSyntax.TryParse( text, out _, out var error ) );

        Assert.Equal( $"Unsupported key '{token}'.", error );
    }

    /// <summary>The canonical text is what the file keeps and reads back; only the label has the spaces, and it is no spelling to bind.</summary>
    [Fact]
    public void TheLabelIsForReadingAndTheDisplayReadsBack( )
    {
        Assert.True( KeybindingSyntax.TryParse( "Ctrl+Alt+MouseExtra2", out var parsed, out _ ) );

        Assert.Equal( "Ctrl+Alt+MouseExtra2", parsed.Display );
        Assert.Equal( "Ctrl+Alt+Mouse Extra 2", parsed.Label );
        Assert.True( KeybindingSyntax.TryParse( parsed.Display, out var again, out _ ) );
        Assert.Equal( parsed, again );
        Assert.False( KeybindingSyntax.TryParse( parsed.Label, out _, out _ ) );
        Assert.Equal( "Ctrl+Z", MouseButtonNames.ToLabel( "Ctrl+Z" ) );
        Assert.Equal( "Ctrl++", MouseButtonNames.ToLabel( "Ctrl++" ) );
    }

    [Fact]
    public void AButtonTakesNoSecondKey( )
    {
        Assert.False( KeybindingSyntax.TryParse( "MouseBack+K", out _, out var error ) );

        Assert.Equal( "Multiple keys specified in binding 'MouseBack+K'.", error );
    }

    [Fact]
    public void OnlyTheSideButtonNamesAreMouseKeys( )
    {
        Assert.All( MouseButtonNames.All, name => Assert.True( MouseButtonNames.IsMouseKey( name ) ) );
        Assert.False( MouseButtonNames.IsMouseKey( "mouseback" ) );
        Assert.False( MouseButtonNames.IsMouseKey( "K" ) );
    }
}
