using Avalonia.Controls;
using Avalonia.LogicalTree;

namespace SharpMarker.Configurator;

/// <summary>
/// Gives the focus back when Settings stops waiting for a save or a read. The wait disables the focused control, which drops its focus,
/// and enabling it again does not bring the focus back; so when the wait ends with nothing focused, the control that had the focus takes
/// it again while it is still enabled in the active window. When the pages were built again meanwhile, the control of the same name takes it.
/// </summary>
/// <param name="name">What the focused control, or the setting it is a part of, is named on the pages.</param>
internal sealed class WaitFocus( Window window, Control? focused, string? name ) : IDisposable
{
    internal static WaitFocus Keep( Window window, string? name = null ) =>
        new( window, window.FocusManager?.GetFocusedElement( ) as Control, name );

    internal string? NameIfUnfocused => window.FocusManager?.GetFocusedElement( ) is null ? focused?.Name : null;

    internal void LeaveRestorationToRebuild( ) => focused = null;

    public void Dispose( )
    {
        if ( focused is null || !IsLeftWithoutFocus( ) )
        {
            return;
        }

        if ( TopLevel.GetTopLevel( focused ) == window )
        {
            focused.Focus( );
        }
        else if ( Successor( ) is { } successor )
        {
            SettingFocus.Focus( successor );
        }
    }

    private bool IsLeftWithoutFocus( ) =>
        window.FocusManager?.GetFocusedElement( ) is null && window is { IsActive: true, IsVisible: true };

    /// <summary>The control that the pages built since show in the place of the one that had the focus.</summary>
    private Control? Successor( )
    {
        if ( name is null )
        {
            return null;
        }

        return window
            .GetLogicalDescendants( )
            .OfType<Control>( )
            .FirstOrDefault( control => control.Name == name );
    }
}
