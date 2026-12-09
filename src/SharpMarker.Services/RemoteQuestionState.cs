using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Services;

internal abstract record RemoteQuestionState
{
    internal sealed record Idle : RemoteQuestionState;

    internal sealed record Waiting( QuestionCall Call, bool HideAfter ) : RemoteQuestionState;

    internal sealed record Editing( QuestionCall Call, bool HideAfter, ScreenQuestion Question ) : RemoteQuestionState;

    internal sealed record Writing( QuestionCall Call, Task<RemoteCommandReply> Work ) : RemoteQuestionState;

    internal QuestionCall? Active => this switch
    {
        Waiting waiting => waiting.Call,
        Editing editing => editing.Call,
        Writing writing => writing.Call,
        _ => null
    };

    internal static RemoteQuestionState After( RemoteQuestionState state, RemoteQuestionEvent change ) => (state, change) switch
    {
        (Idle, RemoteQuestionEvent.Requested requested ) => new Waiting( requested.Call, requested.HideAfter ),
        (Waiting waiting, RemoteQuestionEvent.Opened opened ) => new Editing( waiting.Call, waiting.HideAfter, opened.Question ),
        (Editing editing, RemoteQuestionEvent.Submitted submitted ) => new Writing( editing.Call, submitted.Work ),
        (Waiting waiting, RemoteQuestionEvent.ShowClaimed ) => waiting with { HideAfter = false },
        (Editing editing, RemoteQuestionEvent.ShowClaimed ) => editing with { HideAfter = false },
        (_, RemoteQuestionEvent.Ended ) => new Idle( ),
        _ => state
    };
}

internal abstract record RemoteQuestionEvent
{
    internal sealed record Requested( QuestionCall Call, bool HideAfter ) : RemoteQuestionEvent;

    internal sealed record Opened( ScreenQuestion Question ) : RemoteQuestionEvent;

    internal sealed record Submitted( Task<RemoteCommandReply> Work ) : RemoteQuestionEvent;

    internal sealed record ShowClaimed : RemoteQuestionEvent;

    internal sealed record Ended : RemoteQuestionEvent;
}

internal sealed record QuestionCall( RemoteCommandRequest Request, RemoteQuestionLease Lease, Action<RemoteCommandReply> Complete, UiText? RequestedText );
