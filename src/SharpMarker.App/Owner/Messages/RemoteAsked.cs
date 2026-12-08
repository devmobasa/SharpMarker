using SharpMarker.Services;

namespace SharpMarker.App;

internal sealed record RemoteAsked( RemoteCommandRequest Request, CancellationToken Stop ) : OwnerResult
{
    private readonly TaskCompletionSource<RemoteCommandReply> _reply = new( TaskCreationOptions.RunContinuationsAsynchronously );

    internal Task<RemoteCommandReply> Reply => _reply.Task;

    internal void Complete( RemoteCommandReply reply ) => _reply.TrySetResult( reply );

    internal void Abandon( ) => Complete( new( RemoteReplyCode.Unavailable ) );
}
