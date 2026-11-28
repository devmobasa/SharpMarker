using SharpMarker.Config;
using SharpMarker.Services.Shortcuts;

namespace SharpMarker.Services.Tests;

/// <summary>
/// The side mouse buttons are shortcuts of the overlay alone: the portal is never given one. Nothing feeds the user's keybindings to the
/// portal, which binds five fixed shortcuts by id and description and leaves their triggers to the desktop.
/// </summary>
public sealed class GlobalShortcutsMouseTests
{
    [Fact]
    public void TheGlobalShortcutsNeverIncludeAMouseChord( )
    {
        var registered = GlobalShortcuts.ShortcutIds.Concat( ServiceText.English.Shortcuts.Values )
            .ToArray( );

        Assert.Equal( ["toggle-overlay", "toggle-passthrough", "draw-hold", "draw-toggle", "draw-stroke"], GlobalShortcuts.ShortcutIds );
        foreach ( var name in MouseButtonNames.All )
        {
            Assert.DoesNotContain( registered, text => text.Contains( name, StringComparison.OrdinalIgnoreCase ) );
            Assert.DoesNotContain( registered, text => text.Contains( MouseButtonNames.ToLabel( name ), StringComparison.OrdinalIgnoreCase ) );
        }
    }

    /// <summary>A binding that is a mouse chord is told apart from a key by its key name alone, so a guard has one place to ask.</summary>
    [Fact]
    public void AMouseChordIsToldApartByItsKeyName( )
    {
        Assert.True( KeybindingSyntax.TryParse( "Ctrl+MouseBack", out var mouse, out _ ) );
        Assert.True( KeybindingSyntax.TryParse( "Ctrl+B", out var key, out _ ) );

        Assert.True( MouseButtonNames.IsMouseKey( mouse.Chord.Key ) );
        Assert.False( MouseButtonNames.IsMouseKey( key.Chord.Key ) );
    }
}
