using SharpMarker.Config;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Runtime.Host;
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

    internal OwnerResult? PrepareControl( DaemonControl control, InteractionController controller, CommandReceipts receipts )
    {
        if ( Request.Value is not null )
        {
            receipts.Refuse( this, new( RemoteReplyCode.InvalidRequest ) );

            return null;
        }

        var name = control == DaemonControl.TogglePassthrough ? CommandNames.TogglePassthrough : CommandNames.PassthroughDrawToggle;
        var text = ReplyText( controller.UiText );
        if ( controller.ScreenQuestionCommandRefusal( name, text ) is { } refusal )
        {
            receipts.Refuse( this, new( RemoteReplyCode.Refused, refusal ) );

            return null;
        }

        return control switch
        {
            DaemonControl.DrawOn => new DrawRequested( DrawAction.Press, Request.ClientTime ),
            DaemonControl.DrawOff => new DrawRequested( DrawAction.Release, Request.ClientTime ),
            DaemonControl.DrawToggle => new DrawRequested( DrawAction.Toggle ),
            _ => new PassthroughRequested( )
        };
    }

    internal void Complete( RemoteCommandReply reply ) => _reply.TrySetResult( reply );

    internal void Abandon( ) => Complete( new( RemoteReplyCode.Unavailable ) );
}

internal sealed record QuestionWake : OwnerResult;
