using System.Collections.Frozen;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.Services.Processes;

/// <summary>Keeps a helper failure's typed identity or numeric exit status until the display owner formats it.</summary>
public static class ProcessNotices
{
    /// <summary>The worker text key of each helper failure.</summary>
    private static readonly FrozenDictionary<ProcessFailure, WorkerCode> Codes = new Dictionary<ProcessFailure, WorkerCode>
    {
        [ProcessFailure.Start] = WorkerCode.Start,
        [ProcessFailure.Timeout] = WorkerCode.Timeout,
        [ProcessFailure.Canceled] = WorkerCode.Canceled,
        [ProcessFailure.OutputLimit] = WorkerCode.OutputLimit,
        [ProcessFailure.Input] = WorkerCode.Input
    }.ToFrozenDictionary( );

    public static WorkerNotice Exit( ProcessResult result )
    {
        if ( result.Feedback is { } feedback )
        {
            return feedback;
        }

        if ( result.Failure is { } failure )
        {
            return Failure( failure );
        }

        return new ProcessExitNotice( result.ExitCode );
    }

    public static WorkerNotice Failure( ProcessFailure failure ) => new WorkerCodeNotice( Codes[failure] );
}
