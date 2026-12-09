using SharpMarker.Config;
using SharpMarker.Interaction.Localization;
using SharpMarker.Services;

namespace SharpMarker.App;

internal sealed record RemoteAsked( RemoteCommandRequest Request, CancellationToken Stop ) : OwnerResult
{
    private readonly TaskCompletionSource<RemoteCommandReply> _reply = new( TaskCreationOptions.RunContinuationsAsynchronously );

    internal Task<RemoteCommandReply> Reply => _reply.Task;

    internal ApplicationText? RequestedText { get; } = Request.Language is { } language
        ? ApplicationLanguages.Shipped.ForLaunch( language ).Resolve( UiLanguageNames.Automatic ).Text
        : null;

    internal UiText ReplyText( UiText fallback ) => RequestedText?.Runtime ?? fallback;

    internal void Complete( RemoteCommandReply reply ) => _reply.TrySetResult( reply );

    internal void Abandon( ) => Complete( new( RemoteReplyCode.Unavailable ) );
}

internal sealed record QuestionWake : OwnerResult;
