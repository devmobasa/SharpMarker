namespace SharpMarker.Config;

/// <summary>
/// A two-state command's labels for what running it does next: <see cref="WhileOff"/> while its state is off, such as "Show status bar",
/// and <see cref="WhileOn"/> while it is on, such as "Hide status bar". The command's stable label stays its name everywhere else.
/// </summary>
public sealed record ToggleLabels( string WhileOff, string WhileOn )
{
    /// <summary>The label for the state the command finds now.</summary>
    public string For( bool on ) => on ? WhileOn : WhileOff;
}
