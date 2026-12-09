namespace SharpMarker.Services;

/// <summary>The request's timeout and the connection's lifetime, usable on any host's command channel.</summary>
public sealed class RemoteQuestionLease : IDisposable
{
    private readonly CancellationTokenSource _timeout;

    private readonly CancellationTokenSource _stop;

    private readonly CancellationTokenRegistration _wake;

    public RemoteQuestionLease( RemoteQuestionSpec question, CancellationToken disconnected, TimeProvider time, Action wake )
    {
        Deadline = time.GetTimestamp( ) + question.TimeoutSeconds * time.TimestampFrequency;
        _timeout = new( TimeSpan.FromSeconds( question.TimeoutSeconds ), time );
        _stop = CancellationTokenSource.CreateLinkedTokenSource( disconnected, _timeout.Token );
        Stop = _stop.Token;
        _wake = Stop.Register( wake );
    }

    public CancellationToken Stop { get; }

    internal long Deadline { get; }

    public static RemoteReplyCode? Refusal( RemoteCommandRequest request, bool remoteEnabled, bool questionOpen )
    {
        if ( request.Question is not { IsValid: true } )
        {
            return RemoteReplyCode.InvalidRequest;
        }

        if ( !remoteEnabled )
        {
            return RemoteReplyCode.RemoteControlDisabled;
        }

        return questionOpen ? RemoteReplyCode.QuestionBusy : null;
    }

    public RemoteReplyCode? StopReason( bool remoteEnabled, bool stopping )
    {
        if ( _timeout.IsCancellationRequested )
        {
            return RemoteReplyCode.TimedOut;
        }

        if ( stopping )
        {
            return RemoteReplyCode.Unavailable;
        }

        if ( !remoteEnabled )
        {
            return RemoteReplyCode.RemoteControlDisabled;
        }

        return Stop.IsCancellationRequested ? RemoteReplyCode.Unavailable : null;
    }

    public void Cancel( ) => _stop.Cancel( );

    public void Dispose( )
    {
        _wake.Dispose( );
        Cancel( );
        _stop.Dispose( );
        _timeout.Dispose( );
    }
}
