using System.Collections.Immutable;
using SharpMarker.Interaction.Presentation;

namespace SharpMarker.App;

/// <summary>A daemon command queued for the showing to come, with the receipt its refusals are recorded against.</summary>
internal readonly record struct QueuedCommand( string Name, ulong Receipt, RemoteAsked? Remote, bool FromActivationSocket );

/// <summary>
/// What the showing still to come opens with: frozen, passthrough and the activation token, which the overlay takes as it is made; the
/// drawing and the queued commands, which its first frame takes; whether the queue's limit was reported for this showing; and the start
/// time of the command-line press that holds, which a release is ordered against. A hide drops all of it unless a showing follows the hide.
/// </summary>
internal sealed record PendingShowing(
    bool Frozen,
    bool Passthrough,
    string? ActivationToken,
    DrawRequest? Drawing,
    long? CliPress,
    ImmutableArray<QueuedCommand> Commands,
    bool QueueReported )
{
    /// <summary>Nothing asked of a showing to come.</summary>
    internal static PendingShowing None { get; } = new( false, false, null, null, null, [], false );
}
