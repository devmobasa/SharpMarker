using System.Diagnostics;

namespace SharpMarker.Platform.Wayland;

/// <summary>What the overlay does with its keyboard request after an event of <see cref = "DialogKeyboardClaim"/>.</summary>
internal enum DialogKeyboardTransition
{
    /// <summary>Nothing changes.</summary>
    None,

    /// <summary>The exclusive request ends: the overlay asks for the keyboard on demand again, as it does otherwise.</summary>
    ShareKeyboard,
}

/// <summary>
/// The exclusive keyboard request of an overlay mapped again after an import's file dialog, and when it ends.
/// </summary>
/// <remarks>
/// <para>
/// When the file dialog closes, Hyprland 0.56.2 can give the keyboard to another window after the overlay has been
/// mapped again, and that window would keep it. A layer surface that asks for the keyboard exclusively keeps it. The
/// request must never trap the keyboard, though: keys that reach the overlay run its shortcuts. So the claim ends
/// <see cref = "SettleTime"/> after the overlay has the keyboard focus (<c>wl_keyboard.enter</c> on its surface), at its
/// first key press or completed click, and in any case <see cref = "HoldLimit"/> after the overlay asked to be mapped
/// again. While the claim holds, Hyprland delivers a click on a window of another output to the overlay; ending the
/// claim when that click's button is released lets Hyprland give the clicked window the keyboard.
/// </para>
/// <para>
/// The settle time is there because the focus comes first: on isolated Hyprland 0.56.2 the overlay received the
/// keyboard 2–11 ms after the dialog's answer while the dialog's window closed between 8 ms before and 10 ms after it.
/// Ending the claim at the focus itself let the closing dialog hand the keyboard to the window below in 8 of 10 dialogs.
/// </para>
/// <para>Times are <see cref = "Stopwatch"/> timestamps, as for the model's timers and key repeat.</para>
/// </remarks>
internal sealed class DialogKeyboardClaim( TimeProvider? time = null )
{
    /// <summary>The longest the overlay asks for the keyboard exclusively after a file dialog: one second.</summary>
    public static readonly TimeSpan HoldLimit = TimeSpan.FromSeconds( 1 );

    /// <summary>How long the overlay keeps its exclusive request once it has the keyboard focus: 250 milliseconds.</summary>
    public static readonly TimeSpan SettleTime = TimeSpan.FromMilliseconds( 250 );

    private long? _heldUntil;

    /// <summary>When the claim ends at the latest, or <see langword="null"/> while the keyboard is not claimed.</summary>
    public long? Deadline => _heldUntil;

    /// <summary>The overlay asks to be mapped again after a file dialog and asks for the keyboard exclusively.</summary>
    public void Hold( long now ) => _heldUntil = now + Ticks( HoldLimit );

    /// <summary>The overlay's surface received the keyboard focus: the claim ends <see cref = "SettleTime"/> later, or earlier.</summary>
    public void OnKeyboardEnter( long now )
    {
        if ( _heldUntil is { } deadline )
        {
            _heldUntil = Math.Min( deadline, now + Ticks( SettleTime ) );
        }
    }

    /// <summary>A key was pressed, or a click completed, on the overlay.</summary>
    public DialogKeyboardTransition OnInput( ) => End( );

    /// <summary>Time passed; the claim ends once <see cref = "Deadline"/> is reached.</summary>
    public DialogKeyboardTransition OnTick( long now ) => _heldUntil is { } deadline && now >= deadline ? End( ) : DialogKeyboardTransition.None;

    /// <summary>
    /// The overlay gave up the keyboard (it is hidden for another dialog) or its session ends: the claim is forgotten,
    /// and nothing is asked for.
    /// </summary>
    public void Forget( ) => _heldUntil = null;

    private long Ticks( TimeSpan duration ) => ( long ) (duration.TotalSeconds * (time ?? TimeProvider.System).TimestampFrequency);

    private DialogKeyboardTransition End( )
    {
        if ( _heldUntil is null )
        {
            return DialogKeyboardTransition.None;
        }

        _heldUntil = null;

        return DialogKeyboardTransition.ShareKeyboard;
    }
}
