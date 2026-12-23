using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Services;

namespace SharpMarker.App;

/// <summary>The host's readiness to open a question on the owner thread.</summary>
internal enum QuestionShowing
{
    Hidden, Opening, Ready, Stopped
}

/// <summary>Owns admission, the question lease, canvas restoration and the reply on the host's owner thread.</summary>
internal sealed class QuestionRequests( InteractionController controller, TimeProvider time, Action wake, Action<Outcome> apply,
    Action<bool> setShowing, Func<QuestionResult.Send, string, UiText, CancellationToken, Task<RemoteCommandReply>>? write )
{
    private RemoteQuestionState _question = new RemoteQuestionState.Idle( );

    public PendingQuestionView? Pending => _question switch
    {
        RemoteQuestionState.Pending pending => View( pending.Call, pending.HideAfter, pending.Refusal ),
        RemoteQuestionState.Waiting { Call.Request.Question.Now: false } waiting => View( waiting.Call, waiting.HideAfter ),
        _ => null
    };

    public bool IsLocatingOutput => _question is RemoteQuestionState.Waiting { LocateOutput: true };

    private static PendingQuestionView View( QuestionCall call, bool hideAfter, Func<UiText, string>? refusal = null ) =>
        new( call.Request.Question!.Text, call.Lease.Deadline, hideAfter, refusal );

    public void Request( RemoteCommandRequest request, CancellationToken disconnected, Action<RemoteCommandReply> complete, bool remoteEnabled,
        bool wantsShowing, UiText? requestedText )
    {
        var refusal = RemoteQuestionLease.Refusal( request, remoteEnabled, _question.Active is not null );
        if ( refusal is { } code )
        {
            complete( new( code ) );

            return;
        }

        var lease = new RemoteQuestionLease( request.Question!, disconnected, time, wake );
        var call = new QuestionCall( request, lease, complete, requestedText );
        ChangeQuestion( new RemoteQuestionEvent.Requested( call, !wantsShowing ) );
        if ( !wantsShowing )
        {
            setShowing( true );
        }

        if ( !request.Question!.Now )
        {
            request.QuestionAccepted?.Invoke( );
        }
    }

    public void KeepShowing( ) => ChangeQuestion( new RemoteQuestionEvent.ShowClaimed( ) );

    public bool Mark( bool locateOutput = true )
    {
        if ( _question is RemoteQuestionState.Pending )
        {
            ChangeQuestion( new RemoteQuestionEvent.Marked( locateOutput ) );

            return true;
        }

        return Pending is not null;
    }

    public void CancelPending( )
    {
        if ( Pending is not null )
        {
            FinishQuestion( new( RemoteReplyCode.Cancelled ) );
        }
    }

    public void Hiding( bool reopening )
    {
        if ( _question is RemoteQuestionState.Editing || !reopening && _question is RemoteQuestionState.Waiting or RemoteQuestionState.Pending )
        {
            FinishQuestion( new( RemoteReplyCode.Cancelled ), alreadyHiding: true );
        }
    }

    public void Advance( QuestionShowing showing, bool remoteEnabled, Func<CancellationToken, bool?>? prepareOutput = null )
    {
        var call = _question.Active;
        if ( call is null )
        {
            return;
        }

        var stop = call.Lease.StopReason( remoteEnabled, showing == QuestionShowing.Stopped );
        if ( _question is RemoteQuestionState.Writing writing )
        {
            AdvanceWriting( writing, stop );

            return;
        }

        if ( stop is { } code )
        {
            FinishQuestion( new( code ), alreadyHiding: showing == QuestionShowing.Stopped );

            return;
        }

        switch ( _question )
        {
            case RemoteQuestionState.Waiting waiting when showing == QuestionShowing.Ready:
                OpenQuestion( waiting, prepareOutput );

                break;
            case RemoteQuestionState.Waiting or RemoteQuestionState.Pending when showing == QuestionShowing.Hidden:
                FinishQuestion( new( RemoteReplyCode.Unavailable ) );

                break;
            case RemoteQuestionState.Editing editing:
                AdvanceQuestionEdit( editing );

                break;
        }
    }

    private void AdvanceWriting( RemoteQuestionState.Writing writing, RemoteReplyCode? stop )
    {
        if ( !writing.Work.IsCompleted )
        {
            if ( stop is not null )
            {
                writing.Call.Lease.Cancel( );
            }

            return;
        }

        // Publication wins once the directory has been moved. Before that point, the writer can still report cancellation.
        var reply = writing.Work.IsCompletedSuccessfully ? writing.Work.Result : new RemoteCommandReply( RemoteReplyCode.Refused );
        if ( reply.Code == RemoteReplyCode.Unavailable && stop is { } code )
        {
            reply = reply with { Code = code };
        }

        FinishQuestion( reply );
    }

    private void OpenQuestion( RemoteQuestionState.Waiting waiting, Func<CancellationToken, bool?>? prepareOutput )
    {
        var request = waiting.Call.Request;
        var spec = request.Question!;
        if ( !spec.Now && controller.ScreenQuestionAdmissionRefusal( ) is { } refusal )
        {
            ChangeQuestion( new RemoteQuestionEvent.AdmissionRefused( refusal ) );

            return;
        }

        if ( waiting.LocateOutput && prepareOutput is not null )
        {
            var ready = prepareOutput( waiting.Call.Lease.Stop );
            if ( ready == false )
            {
                ChangeQuestion( new RemoteQuestionEvent.AdmissionRefused( static text => text.Capture.QuestionChooseDisplay ) );
            }

            if ( ready != true )
            {
                return;
            }
        }

        var question = controller.BeginScreenQuestion( spec.Text, spec.Target, request.Origin );
        if ( question is null )
        {
            FinishQuestion( new( RemoteReplyCode.Unavailable ) );

            return;
        }

        ChangeQuestion( new RemoteQuestionEvent.Opened( question ) );
        apply( question.Opening );
    }

    private void AdvanceQuestionEdit( RemoteQuestionState.Editing editing )
    {
        switch ( editing.Question.Result )
        {
            case QuestionResult.Cancel:
                FinishQuestion( new( RemoteReplyCode.Cancelled ) );

                break;
            case QuestionResult.Unavailable:
                FinishQuestion( new( RemoteReplyCode.Unavailable ) );

                break;
            case QuestionResult.Send answer:
                SubmitQuestion( editing, answer );

                break;
        }
    }

    private void SubmitQuestion( RemoteQuestionState.Editing editing, QuestionResult.Send answer )
    {
        var call = editing.Call;
        var text = call.RequestedText ?? controller.UiText;
        var work = write?.Invoke( answer, call.Request.Question!.Text, text, call.Lease.Stop );
        if ( work is null )
        {
            FinishQuestion( new( RemoteReplyCode.Unavailable ) );

            return;
        }

        ChangeQuestion( new RemoteQuestionEvent.Submitted( work ) );
        RestoreQuestionShowing( editing.Question, editing.HideAfter );
        _ = WakeAfterWriting( work );
    }

    private async Task WakeAfterWriting( Task work )
    {
        await work.ConfigureAwait( ConfigureAwaitOptions.SuppressThrowing );
        wake( );
    }

    public void FinishShutdown( )
    {
        Advance( QuestionShowing.Stopped, remoteEnabled: true );
        FinishQuestion( new( RemoteReplyCode.Unavailable ), alreadyHiding: true );
    }

    private void FinishQuestion( RemoteCommandReply reply, bool alreadyHiding = false )
    {
        var prior = _question;
        if ( prior.Active is not { } call )
        {
            return;
        }

        ChangeQuestion( new RemoteQuestionEvent.Ended( ) );
        if ( prior is RemoteQuestionState.Editing editing )
        {
            RestoreQuestionShowing( editing.Question, editing.HideAfter && !alreadyHiding );
        }
        else if ( !alreadyHiding && prior is RemoteQuestionState.Waiting { HideAfter: true } or RemoteQuestionState.Pending { HideAfter: true } )
        {
            setShowing( false );
        }

        call.Lease.Dispose( );
        call.Complete( reply );
    }

    private void RestoreQuestionShowing( ScreenQuestion question, bool hide )
    {
        apply( controller.EndScreenQuestion( question ) );
        if ( hide )
        {
            setShowing( false );
        }
    }

    private void AnswerFromChip( bool mark )
    {
        if ( mark )
        {
            Mark( locateOutput: false );
        }
        else
        {
            CancelPending( );
        }
    }

    private void ChangeQuestion( RemoteQuestionEvent change )
    {
        var previous = Pending;
        _question = RemoteQuestionState.After( _question, change );
        var next = Pending;
        if ( previous != next )
        {
            var keepEmpty = previous is { ChipOnly: true } && _question is RemoteQuestionState.Idle;
            controller.SetPendingQuestion( next, AnswerFromChip, keepEmpty );
            apply( Outcome.Consumed );
        }
    }
}
