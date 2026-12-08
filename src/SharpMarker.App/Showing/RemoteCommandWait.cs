using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Operations;
using SharpMarker.Services;

namespace SharpMarker.App;

/// <summary>An accepted command waits on the activity rows it started, by operation identity.</summary>
internal sealed record RemoteCommandWait( RemoteAsked Received, OperationId[] Operations, Func<OperationId, ActivityEntry?> Find )
{
    internal RemoteCommandReply? Result( UiText text )
    {
        string? failure = null;
        foreach ( var id in Operations )
        {
            var entry = Find( id );
            if ( entry is null || entry.Value.State == ActivityState.Running )
            {
                return null;
            }

            if ( entry.Value.State is ActivityState.Failed or ActivityState.Cancelled )
            {
                failure ??= entry.Value.Feedback?.Format( text ) ?? entry.Value.Reason ?? text.Workers.Messages[WorkerNoticeId.OperationCanceled];
            }
        }

        return failure is null ? new( RemoteReplyCode.Done ) : new( RemoteReplyCode.Refused, failure );
    }
}
