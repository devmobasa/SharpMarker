using Microsoft.Extensions.Logging;
using SharpMarker.Foundation;

namespace SharpMarker.App;

/// <summary>
/// The steps of a shutdown or a disposal: each runs whatever happened to the ones before it, a failure is logged, and
/// <see cref="Failed"/> says afterwards whether any step failed.
/// </summary>
internal sealed class ShutdownSteps( ILogger logger )
{
    internal bool Failed { get; private set; }

    internal void Run( Action step )
    {
        try
        {
            step( );
        }
        catch ( Exception error ) when ( !FailurePolicy.IsOutOfMemory( error ) )
        {
            Failed = true;
            logger.LogError( error, "Shutdown operation failed; remaining cleanup and final save will still be attempted." );
        }
    }

    /// <summary>Notes a failure that a step reported by its result rather than by an exception, and that is already logged.</summary>
    internal void Fail( ) => Failed = true;
}
