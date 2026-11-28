using global::Wayland;

namespace SharpMarker.Platform.Wayland;

internal interface IWaylandShellAdapter : IDisposable
{
    string ProtocolName { get; }

    bool RequiresFocusConfirmation { get; }

    bool SupportsKeyboardClaim { get; }

    bool TryAssignRole( WaylandConnection connection, WaylandConnection.OutputHost? targetOutput, WlSurface surface, IWaylandShellEvents events );

    void AcknowledgeConfigure( uint serial, int width, int height );

    /// <summary>
    /// Stops asking for keyboard focus, so the compositor can give it to another window; takes effect with the next
    /// commit. Unmapping alone does not release it everywhere: Hyprland 0.56.2 keeps an unmapped layer surface focused.
    /// </summary>
    void ReleaseKeyboard( );

    /// <summary>
    /// Sends the role state again before an unmapped surface is mapped once more: unmapping returns the role to the
    /// state it had right after it was created. This also asks for keyboard focus again, and a layer surface asks for
    /// it exclusively until <see cref = "ShareKeyboard"/>: when the file dialog closes, Hyprland 0.56.2 can focus another
    /// window after the overlay has been mapped again, and that window would keep the keyboard.
    /// </summary>
    void PrepareRemap( );

    /// <summary>
    /// Asks for keyboard focus only on demand again, as before the surface was unmapped, once the overlay that
    /// <see cref = "PrepareRemap"/> mapped again has the keyboard focus, has been used, or has asked for long enough
    /// (<see cref = "DialogKeyboardClaim"/>); takes effect with the next commit.
    /// </summary>
    void ShareKeyboard( );

    /// <summary>
    /// Asks for the keyboard exclusively, as <see cref = "PrepareRemap"/> does, without sending the role state again: passthrough ending
    /// takes the keyboard back from the window that had it, until <see cref = "ShareKeyboard"/>; takes effect with the next commit.
    /// </summary>
    void ClaimKeyboard( );
}

internal interface IWaylandShellEvents
{
    void OnConfigured( uint serial, uint width, uint height );

    void OnClosed( );
}
