using SharpMarker.Services.Persistence;

namespace SharpMarker.Hosting;

/// <summary>The recovery copy of a final save that failed could not be written either, so the edits since the last good save are lost.</summary>
public sealed class SessionRecoveryException( SessionOperationResult result, string message )
    : IOException( "Recovery save failed: " + message, result.Failure?.Exception )
{
    public SessionFailureReason Reason { get; } = SessionFailureReason.Of( result );
}
