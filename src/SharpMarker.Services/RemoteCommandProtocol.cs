using System.Text.Json;
using System.Text.Json.Serialization;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Services;

public enum RemoteRequestKind
{
    Command,
    ListCommands,
    Status,
    Question
}

public enum RemoteReplyCode
{
    Done,
    Refused,
    UnknownCommand,
    TargetMissing,
    MatchedSeveral,
    NotRunning,
    Unavailable,
    InvalidRequest,
    Cancelled,
    TimedOut,
    RemoteControlDisabled,
    QuestionBusy,
    QuestionPending
}

public sealed record RemoteCommandRequest( RemoteRequestKind Kind, string? Command = null, string? Value = null,
    ExternalCommandOrigin Origin = ExternalCommandOrigin.Cli, long ClientTime = 0, bool Wait = false, string? Language = null,
    RemoteQuestionSpec? Question = null )
{
    /// <summary>
    /// The listener sets this for a question whose caller wants to hear that it is pending. The owner of the question calls it once, when it has
    /// taken a question that waits for the user, and the listener then tells the caller. It never travels with the request.
    /// </summary>
    [JsonIgnore]
    public Action? QuestionAccepted { get; init; }
}

public sealed record RemoteCommandReply( RemoteReplyCode Code, string? Message = null, ExternalCommandCandidate[]? Candidates = null,
    JsonElement? Data = null )
{
    [JsonIgnore]
    public bool AfterEndpointClosed { get; init; }
}

[JsonSourceGenerationOptions( PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase )]
[JsonSerializable( typeof( RemoteCommandRequest ) )]
[JsonSerializable( typeof( RemoteCommandReply ) )]
internal sealed partial class RemoteCommandJson : JsonSerializerContext;
