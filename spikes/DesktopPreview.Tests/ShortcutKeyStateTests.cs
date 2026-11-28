using Avalonia.Headless.XUnit;
using Avalonia.Input;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class ShortcutKeyStateTests
{
    [AvaloniaFact]
    public void PlainLetterHeldAtAnAvailabilityTransitionDoesNotConsumeTheNextShortcut( )
    {
        var toggles = 0;
        using var delivery = new PreviewShortcutDelivery( ( ) => toggles++, action => action( ) );
        var held = MacDrawingShortcut.IsChordHeld( PreviewShortcut.Default, keyDown: true, flags: 0 );

        delivery.ResetForLifecycle( held );
        // Plain D is released outside the registered hotkey; Carbon supplies no release callback for it.
        delivery.Post( true );
        delivery.Post( false );

        Assert.Equal( 1, toggles );
    }

    [Theory]
    [InlineData( KeyModifiers.Control | KeyModifiers.Shift, true, 0x60000UL, true )]
    [InlineData( KeyModifiers.Control | KeyModifiers.Shift, true, 0x40000UL, false )]
    [InlineData( KeyModifiers.Control | KeyModifiers.Shift, true, 0x20000UL, false )]
    [InlineData( KeyModifiers.Control | KeyModifiers.Shift, false, 0x60000UL, false )]
    [InlineData( KeyModifiers.Meta | KeyModifiers.Alt, true, 0x180000UL, true )]
    [InlineData( KeyModifiers.Meta | KeyModifiers.Alt, true, 0x100000UL, false )]
    [InlineData( KeyModifiers.Meta | KeyModifiers.Alt, true, 0x80000UL, false )]
    public void HeldStateRequiresTheRegisteredLetterAndEveryRegisteredModifier( KeyModifiers modifiers, bool keyDown, ulong flags, bool expected )
    {
        var gesture = new PreviewShortcut( Key.D, modifiers );

        Assert.Equal( expected, MacDrawingShortcut.IsChordHeld( gesture, keyDown, flags ) );
    }
}
