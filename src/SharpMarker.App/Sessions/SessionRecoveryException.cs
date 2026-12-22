using SharpMarker.Services.Persistence;

namespace SharpMarker.App;

/// <summary>The recovery copy of a final save that failed could not be written either, so the edits since the last good save are lost.</summary>
internal sealed class SessionRecoveryException( SessionOperationResult result )
    : IOException( "Recovery save failed: " + SessionDiagnosticText.Describe( result ), result.Failure?.Exception )
{
    internal SessionFailureReason Reason { get; } = SessionFailureReason.Of( result );
}
