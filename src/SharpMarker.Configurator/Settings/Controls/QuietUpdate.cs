namespace SharpMarker.Configurator;

/// <summary>
/// An owner setting its controls' values itself: what a control reports meanwhile is the value it was given, not an edit. Each control,
/// page or window keeps its own and asks <see cref="IsRunning"/> in the handlers that report edits; the window shares one with the
/// setting fields that edit the draft through paths of their own. <see cref="Run"/> clears it even when the update throws.
/// </summary>
internal sealed class QuietUpdate
{
    /// <summary>Whether the owner is setting its controls' values now.</summary>
    internal bool IsRunning { get; private set; }

    /// <summary>Runs <paramref name="update"/> while the owner sets its controls' values, so what they report edits nothing.</summary>
    internal void Run( Action update )
    {
        IsRunning = true;
        try
        {
            update( );
        }
        finally
        {
            IsRunning = false;
        }
    }
}
