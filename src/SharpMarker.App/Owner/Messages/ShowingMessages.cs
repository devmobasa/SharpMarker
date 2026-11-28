namespace SharpMarker.App;

internal sealed record ShowRequested : OwnerResult;

/// <param name="Frozen">A toggle that shows the overlay opens it frozen: <c>--toggle --frozen</c>.</param>
internal sealed record ToggleRequested( long Timestamp, bool Frozen = false, string? ActivationToken = null ) : OwnerResult;

/// <summary><c>wayscriber --passthrough</c>: passthrough on or off, or a hidden overlay shown with it on.</summary>
internal sealed record PassthroughRequested : OwnerResult;

/// <summary>
/// What a drawing request from outside the overlay asks: a held key pressed or released, sticky drawing on or off, or one drawing action.
/// </summary>
internal enum DrawAction
{
    Press,
    Release,
    Toggle,
    Stroke
}

/// <summary>
/// A drawing request from a portal shortcut or the command line. <see cref="ClientTime"/> is the command-line process's start time, for
/// ordering its separate press and release processes; null for the portal, which delivers both edges in order.
/// </summary>
internal sealed record DrawRequested( DrawAction Action, long? ClientTime = null ) : OwnerResult;

/// <summary>A held request's time to get the keyboard ran out.</summary>
internal sealed record HoldDeadline( long Generation ) : OwnerResult;

internal sealed record CommandRequested( string Name ) : OwnerResult;

internal sealed record FocusedOutputFound( long Showing, string? Output, Exception? Failure = null ) : OwnerResult;

internal sealed record StopRequested( bool Failed = false ) : OwnerResult;
