using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Sessions;
namespace SharpMarker.Interaction.Runtime.Host;

internal sealed partial class InteractionRuntime
{
    private OperationId? _completingActivity;

    /// <summary>The operation whose completion is being dispatched, whose activity row a refused publication fails; none otherwise.</summary>
    internal OperationId? CompletingActivity => _completingActivity;

    private void DescribeActivityRequests( Outcome result, CommandDef command )
    {
        foreach ( var effect in result.Effects )
        {
            if ( effect is not OperationRequest request || !State.Operations.TrySlot( request.Operation, out var slot ) )
            {
                continue;
            }

            var history = State.Operations.History;
            var name = slot is OperationSlot.Export or OperationSlot.Capture ? null : command.Label;
            history.Describe( request.Operation, name, command.Name );
        }
    }

    private static bool IsActivityCancelled( WorkerNotice? notice ) => notice is FixedWorkerNotice
    {
        Kind: WorkerNoticeId.OperationCanceled or WorkerNoticeId.CaptureCanceled or WorkerNoticeId.ImportCanceled or
        WorkerNoticeId.SettingsCanceled or WorkerNoticeId.AboutCanceled or
        WorkerNoticeId.SessionOperationCanceled or WorkerNoticeId.OpenSessionCanceled or WorkerNoticeId.AcquisitionCanceled
    };

    /// <summary>Ends the retired operation's row once, as its completion says, and dispatches the completion, which may still fail it.</summary>
    private Outcome FinishActivity( OperationSlot slot, OperationCompletion completion, OperationId operation )
    {
        var history = State.Operations.History;
        var feedback = completion.Failure?.Feedback ?? completion.Notice?.Feedback;
        if ( IsActivityCancelled( feedback ) )
        {
            history.Change( operation, ActivityChange.Cancelled, completion.Describe( UiText ), feedback );
        }
        else if ( ActivityFailure( completion ) is { } failure )
        {
            history.Change( operation, ActivityChange.Failed, failure.Reason, failure.Feedback );
        }
        else
        {
            history.Change( operation, ActivityChange.Done );
        }

        _completingActivity = operation;
        try
        {
            var result = Dispatch( slot, completion, operation );
            Results.Completion( completion );

            return result;
        }
        finally
        {
            _completingActivity = null;
        }
    }

    /// <summary>Session resolution carries its result in the payload; adoption failures arrive as typed notices.</summary>
    private (string Reason, WorkerNotice? Feedback)? ActivityFailure( OperationCompletion completion )
    {
        if ( completion.Failure is { } failure )
        {
            return (failure.Describe( UiText ), failure.Feedback);
        }

        if ( completion.Notice?.Feedback is SessionNotOpenedNotice notice )
        {
            return (completion.Describe( UiText ), notice);
        }

        if ( completion is OperationCompletion<SessionFileResolved> resolved && resolved.TryGetValue( out var result ) && !result.Success )
        {
            return (result.Notice, result.FailureFeedback);
        }

        return null;
    }
}
