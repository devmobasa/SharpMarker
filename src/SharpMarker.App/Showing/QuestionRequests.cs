using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Services;

namespace SharpMarker.App;

internal sealed class QuestionRequests( OwnerContext context, ShowingHooks hooks )
{
    private RemoteQuestionState _question = new RemoteQuestionState.Idle( );

    internal void Request( ShowingLifecycle showing, RemoteAsked received )
    {
        var refusal = RemoteQuestionLease.Refusal( received.Request, context.Host.Config.Daemon.AllowRemoteControl, _question.Active is not null );
        if ( refusal is { } code )
        {
            received.Complete( new( code ) );

            return;
        }

        var lease = new RemoteQuestionLease( received.Request.Question!, received.Stop, context.Time, WakeQuestion );
        var call = new QuestionCall( received, lease );
        ChangeQuestion( new RemoteQuestionEvent.Requested( call, !showing.Current.WantsShowing ) );
        if ( !showing.Current.WantsShowing )
        {
            showing.Show( );
        }
    }

    internal void KeepShowing( ) => ChangeQuestion( new RemoteQuestionEvent.ShowClaimed( ) );

    internal void Hiding( ShowingLifecycle showing, bool reopening )
    {
        if ( _question is RemoteQuestionState.Editing || !reopening && _question is RemoteQuestionState.Waiting )
        {
            FinishQuestion( showing, new( RemoteReplyCode.Cancelled ), alreadyHiding: true );
        }
    }

    internal void Advance( ShowingLifecycle showing )
    {
        var call = _question.Active;
        if ( call is null )
        {
            return;
        }

        var stop = call.Lease.StopReason( context.Host.Config.Daemon.AllowRemoteControl, showing.Stopped );
        if ( _question is RemoteQuestionState.Writing writing )
        {
            AdvanceWriting( showing, writing, stop );

            return;
        }

        if ( stop is { } code )
        {
            FinishQuestion( showing, new( code ) );

            return;
        }

        switch ( _question )
        {
            case RemoteQuestionState.Waiting waiting when showing.Current is ShowingState.Open { Finished: true }:
                OpenQuestion( showing, waiting );

                break;
            case RemoteQuestionState.Waiting when showing.Current is ShowingState.Hidden:
                FinishQuestion( showing, new( RemoteReplyCode.Unavailable ) );

                break;
            case RemoteQuestionState.Editing editing:
                AdvanceQuestionEdit( showing, editing );

                break;
        }
    }

    private void AdvanceWriting( ShowingLifecycle showing, RemoteQuestionState.Writing writing, RemoteReplyCode? stop )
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

        FinishQuestion( showing, reply );
    }

    private void OpenQuestion( ShowingLifecycle showing, RemoteQuestionState.Waiting waiting )
    {
        var request = waiting.Call.Request.Request;
        var spec = request.Question!;
        var question = context.Controller.BeginScreenQuestion( spec.Text, spec.Target, request.Origin );
        if ( question is null )
        {
            FinishQuestion( showing, new( RemoteReplyCode.Unavailable ) );

            return;
        }

        ChangeQuestion( new RemoteQuestionEvent.Opened( question ) );
        context.Host.Run( question.Opening );
    }

    private void AdvanceQuestionEdit( ShowingLifecycle showing, RemoteQuestionState.Editing editing )
    {
        switch ( editing.Question.Result )
        {
            case QuestionResult.Cancel:
                FinishQuestion( showing, new( RemoteReplyCode.Cancelled ) );

                break;
            case QuestionResult.Unavailable:
                FinishQuestion( showing, new( RemoteReplyCode.Unavailable ) );

                break;
            case QuestionResult.Send answer:
                SubmitQuestion( showing, editing, answer );

                break;
        }
    }

    private void SubmitQuestion( ShowingLifecycle showing, RemoteQuestionState.Editing editing, QuestionResult.Send answer )
    {
        var call = editing.Call;
        var text = call.Request.ReplyText( context.Controller.UiText );
        var work = hooks.WriteQuestion?.Invoke( answer, call.Request.Request.Question!.Text, text, call.Lease.Stop );
        if ( work is null )
        {
            FinishQuestion( showing, new( RemoteReplyCode.Unavailable ) );

            return;
        }

        ChangeQuestion( new RemoteQuestionEvent.Submitted( work ) );
        RestoreQuestionShowing( showing, editing.Question, editing.HideAfter );
        _ = WakeAfterWriting( work );
    }

    private async Task WakeAfterWriting( Task work )
    {
        await work.ConfigureAwait( ConfigureAwaitOptions.SuppressThrowing );
        WakeQuestion( );
    }

    private void WakeQuestion( ) => context.Completions.Post( new QuestionWake( ) );

    internal void FinishQuestion( ShowingLifecycle showing, RemoteCommandReply reply, bool alreadyHiding = false )
    {
        var prior = _question;
        if ( prior.Active is not { } call )
        {
            return;
        }

        ChangeQuestion( new RemoteQuestionEvent.Ended( ) );
        if ( prior is RemoteQuestionState.Editing editing )
        {
            RestoreQuestionShowing( showing, editing.Question, editing.HideAfter && !alreadyHiding );
        }
        else if ( prior is RemoteQuestionState.Waiting { HideAfter: true } && !alreadyHiding )
        {
            HideQuestionShowing( showing );
        }

        call.Lease.Dispose( );
        call.Request.Complete( reply );
    }

    private void RestoreQuestionShowing( ShowingLifecycle showing, ScreenQuestion question, bool hide )
    {
        context.Host.Run( context.Controller.EndScreenQuestion( question ) );
        if ( hide )
        {
            HideQuestionShowing( showing );
        }
    }

    private void HideQuestionShowing( ShowingLifecycle showing )
    {
        if ( !showing.Stopped && showing.Current.WantsShowing )
        {
            showing.HideForQuestion( );
        }
    }

    private void ChangeQuestion( RemoteQuestionEvent change ) => _question = RemoteQuestionState.After( _question, change );
}
