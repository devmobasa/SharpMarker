using System.Text.Json.Serialization;

namespace SharpMarker.Config;

public static class MessageLimits
{
    public const string NoticeKey = "noticeMs";

    public const string ToastKey = "toastMs";

    public const string PauseKey = "toastPauseOnHover";

    public const string PositionKey = "decisionPosition";

    public const string LaterKey = "decisionLater";

    public const string NoticePath = "overlay." + NoticeKey;

    public const string ToastPath = "overlay." + ToastKey;

    public const string PausePath = "overlay." + PauseKey;

    public const string PositionPath = "overlay." + PositionKey;

    public const string LaterPath = "overlay." + LaterKey;

    public const string BottomLeft = "bottomLeft";

    public const string BottomRight = "bottomRight";

    public const string TopCenter = "topCenter";

    public const string UntilRestart = "untilRestart";

    public const string UntilNextOpening = "untilNextOpening";

    public const string UntilChanged = "untilChanged";

    public const int NoticeDefaultMs = 6000;

    public const int NoticeMinimumMs = 2000;

    public const int NoticeMaximumMs = 30000;

    public const int ToastDefaultMs = 8000;

    public const int ToastMinimumMs = 3000;

    public const int ToastMaximumMs = 60000;
}

public enum DecisionPosition
{
    [JsonStringEnumMemberName( MessageLimits.BottomLeft )] BottomLeft,
    [JsonStringEnumMemberName( MessageLimits.BottomRight )] BottomRight,
    [JsonStringEnumMemberName( MessageLimits.TopCenter )] TopCenter
}

public enum DecisionLater
{
    [JsonStringEnumMemberName( MessageLimits.UntilRestart )] UntilRestart,
    [JsonStringEnumMemberName( MessageLimits.UntilNextOpening )] UntilNextOpening,
    [JsonStringEnumMemberName( MessageLimits.UntilChanged )] UntilChanged
}
