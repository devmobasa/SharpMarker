using Avalonia.Controls;

namespace SharpMarker.Configurator;

/// <summary>
/// Gives the focus back when Settings stops waiting for a save or a read. The wait disables the focused control, which drops its focus,
/// and enabling it again does not bring the focus back; so when the wait ends with nothing focused, the control that had the focus takes
/// it again while it is still enabled in the open window.
/// </summary>
internal readonly struct WaitFocus( TopLevel window, Control? focused ) : IDisposable
{
    internal static WaitFocus Keep( TopLevel window ) => new( window, window.FocusManager?.GetFocusedElement( ) as Control );

    public void Dispose( )
    {
        if ( focused is { } control && IsLeftWithoutFocus( control ) )
        {
            control.Focus( );
        }
    }

    private bool IsLeftWithoutFocus( Control control )
    {
        var current = window.FocusManager?.GetFocusedElement( );

        return current is null && window.IsVisible && control.IsEffectivelyEnabled && TopLevel.GetTopLevel( control ) == window;
    }
}
