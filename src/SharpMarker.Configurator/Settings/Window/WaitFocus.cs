using Avalonia.Controls;

namespace SharpMarker.Configurator;

/// <summary>
/// Gives the focus back when Settings stops waiting for a save or a read. The wait disables the focused control, which drops its focus,
/// and enabling it again does not bring the focus back; so when the wait ends with nothing focused, the control that had the focus takes
/// it again while it is still enabled in the active window.
/// </summary>
internal sealed class WaitFocus( Window window, Control? focused ) : IDisposable
{
    internal static WaitFocus Keep( Window window ) => new( window, window.FocusManager?.GetFocusedElement( ) as Control );

    internal string? NameIfUnfocused => window.FocusManager?.GetFocusedElement( ) is null ? focused?.Name : null;

    internal void LeaveRestorationToRebuild( ) => focused = null;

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

        return current is null && window is { IsActive: true, IsVisible: true } && control.IsEffectivelyEnabled && TopLevel.GetTopLevel( control ) == window;
    }
}
