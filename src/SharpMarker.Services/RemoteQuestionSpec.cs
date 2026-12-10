using System.Text.Json.Serialization;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Services;

/// <summary>A still-image question carried by the existing remote command request.</summary>
public sealed record RemoteQuestionSpec( string Text, QuestionTarget Target = QuestionTarget.Screen,
    int TimeoutSeconds = RemoteQuestionSpec.DefaultTimeoutSeconds,
    [property: JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingDefault )] bool Now = false )
{
    public const int MinimumTimeoutSeconds = 1;

    public const int MaximumTimeoutSeconds = 3600;

    public const int DefaultTimeoutSeconds = 120;

    [JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingDefault )]
    public bool ReportPending { get; init; }

    [JsonIgnore]
    public bool IsValid => !string.IsNullOrWhiteSpace( Text ) && Enum.IsDefined( Target ) &&
                           TimeoutSeconds is >= MinimumTimeoutSeconds and <= MaximumTimeoutSeconds;
}
