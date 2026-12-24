using System.Diagnostics;
using Microsoft.Extensions.Logging;
using SharpMarker.Foundation;

namespace SharpMarker.App;

/// <summary>
/// The steps of a shutdown or a disposal: each runs whatever happened to the ones before it, a failure is logged with the step's name, and
/// <see cref="Failed"/> says afterwards whether any step failed.
/// </summary>
internal sealed class ShutdownSteps( ILogger logger )
{
    internal const int BeforeSaveSeconds = 10;

    internal const int TotalSeconds = 30;

    private readonly List<ShutdownStep> _ran = [];

    private long _started;

    internal bool Failed { get; private set; }

    internal IReadOnlyList<ShutdownStep> Ran => _ran;

    internal void Begin( ) => _started = Stopwatch.GetTimestamp( );

    internal TimeSpan Remaining( bool reserveSave = false )
    {
        var budget = TimeSpan.FromSeconds( reserveSave ? BeforeSaveSeconds : TotalSeconds );
        var elapsed = Stopwatch.GetElapsedTime( _started );

        return TimeSpan.FromTicks( Math.Max( 0, (budget - elapsed).Ticks ) );
    }

    internal void Run( ShutdownStep step, Action work )
    {
        _ran.Add( step );
        try
        {
            work( );
        }
        catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
        {
            Failed = true;
            logger.LogError( error, "Shutdown operation failed; remaining cleanup and final save will still be attempted. ({Step})", step );
        }
    }

    internal void WaitFor( ShutdownStep step, Func<Task?> work, bool reserveSave = false ) =>
        Run( step, ( ) => ShutdownWait.For( work( ), Remaining( reserveSave ) ) );

    /// <summary>Notes a failure that a step reported by its result rather than by an exception, and that is already logged.</summary>
    internal void Fail( ) => Failed = true;
}
