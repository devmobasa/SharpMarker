using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Services.Shortcuts;

namespace SharpMarker.Services.Tests;

public sealed class GtkShortcutRoundTripTests
{
    public static TheoryData<string, string, string> Keys
    {
        get
        {
            var cases = new TheoryData<string, string, string>( );
            for ( var number = 1; number <= 35; number++ )
            {
                var key = "F" + number.ToString( CultureInfo.InvariantCulture );
                AddVariants( cases, key );
            }

            foreach ( var key in "abcdefghijklmnopqrstuvwxyz0123456789" )
            {
                AddVariants( cases, key.ToString( ) );
            }

            foreach ( var key in PunctuationAndNamedKeys )
            {
                AddVariants( cases, key );
            }

            cases.Add( "Super+Enter", "<Super>Return", "LOGO+Return" );
            cases.Add( "Super+PageUp", "<Super>Page_Up", "LOGO+Page_Up" );
            cases.Add( "Super+PageDown", "<Super>Page_Down", "LOGO+Page_Down" );
            cases.Add( "Super+Prior", "<Super>Page_Up", "LOGO+Page_Up" );
            cases.Add( "Super+Next", "<Super>Page_Down", "LOGO+Page_Down" );
            cases.Add( "Super+ArrowLeft", "<Super>Left", "LOGO+Left" );
            cases.Add( "Super+LeftBracket", "<Super>bracketleft", "LOGO+bracketleft" );
            cases.Add( "Super+Digit5", "<Super>5", "LOGO+5" );
            cases.Add( "Ctrl+Plus", "<Ctrl><Shift>equal", "CTRL+SHIFT+equal" );
            cases.Add( "Super++", "<Super>plus", "LOGO+plus" );

            return cases;
        }
    }

    [Theory]
    [MemberData( nameof( Keys ) )]
    public void ValidPreferencesStoreGtkKeyNamesAndKeepTheSameXdgTrigger( string input, string gtk, string xdg )
    {
        Assert.True( ToggleShortcut.IsValid( input ) );
        var stored = ToggleShortcut.Normalize( input );

        // GTK3/GTK4 look up GDK names case-sensitively and lowercase letter keyvals.
        // The expected strings use exactly gdkkeysyms.h names, including F1-F35 and Page_Up/Page_Down.
        Assert.Equal( gtk, stored );
        Assert.True( ToggleShortcut.IsValid( stored ) );
        Assert.Equal( stored, ToggleShortcut.Normalize( stored ) );
        Assert.Equal( xdg, PortalTrigger.Convert( input ) );
        Assert.Equal( xdg, PortalTrigger.Convert( stored! ) );
    }

    [Theory]
    [InlineData( "Super+not_a_keysym" )]
    [InlineData( "Super+F36" )]
    [InlineData( "Super+VoidSymbol" )]
    [InlineData( "Super+0x123456" )]
    [InlineData( "Super+U1234" )]
    [InlineData( "Super+XF86Clear" )]
    [InlineData( "Super+XF86Select" )]
    [InlineData( "Super+XF86AudioPlay" )]
    [InlineData( "Super+XF86AudioMute" )]
    [InlineData( "<Super>audiomute" )]
    [InlineData( "Super+Clear" )]
    [InlineData( "Super+Select" )]
    [InlineData( "Super+Menu" )]
    [InlineData( "Super+KP_Add" )]
    [InlineData( "Super+KP_Enter" )]
    [InlineData( "<Super>underscore" )]
    [InlineData( "Super+exclam" )]
    [InlineData( "Super+eacute" )]
    public void NamesOutsideTheCuratedGtkAndXkbSetAreRefused( string input )
    {
        Assert.False( ToggleShortcut.IsValid( input ) );
        Assert.Null( ToggleShortcut.Normalize( input ) );
        Assert.Null( PortalTrigger.Convert( input ) );
    }

    private static void AddVariants( TheoryData<string, string, string> cases, string key )
    {
        var gtk = "<Super>" + key;
        var xdg = "LOGO+" + key;
        cases.Add( "Super+" + key.ToLowerInvariant( ), gtk, xdg );
        cases.Add( "<Super>" + key.ToUpperInvariant( ), gtk, xdg );
    }

    private static readonly string[] PunctuationAndNamedKeys =
    [
        "plus",
        "minus",
        "equal",
        "comma",
        "period",
        "slash",
        "backslash",
        "semicolon",
        "apostrophe",
        "grave",
        "bracketleft",
        "bracketright",
        "space",
        "Return",
        "Tab",
        "Escape",
        "BackSpace",
        "Delete",
        "Insert",
        "Home",
        "End",
        "Page_Up",
        "Page_Down",
        "Up",
        "Down",
        "Left",
        "Right",
        "Print",
        "Pause"
    ];
}
