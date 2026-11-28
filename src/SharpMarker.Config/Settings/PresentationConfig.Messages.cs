namespace SharpMarker.Config;

public sealed partial record PresentationConfig
{
    public int NoticeMs { get; init; } = MessageLimits.NoticeDefaultMs;

    public int ToastMs { get; init; } = MessageLimits.ToastDefaultMs;

    public bool ToastPauseOnHover { get; init; } = true;

    public DecisionPosition DecisionPosition { get; init; } = DecisionPosition.BottomLeft;

    public DecisionLater DecisionLater { get; init; } = DecisionLater.UntilRestart;

    private PresentationConfig WithNormalizedMessages( ) => this with
    {
        NoticeMs = Math.Clamp( NoticeMs, MessageLimits.NoticeMinimumMs, MessageLimits.NoticeMaximumMs ),
        ToastMs = Math.Clamp( ToastMs, MessageLimits.ToastMinimumMs, MessageLimits.ToastMaximumMs ),
        DecisionPosition = Enum.IsDefined( DecisionPosition ) ? DecisionPosition : DecisionPosition.BottomLeft,
        DecisionLater = Enum.IsDefined( DecisionLater ) ? DecisionLater : DecisionLater.UntilRestart
    };
}
