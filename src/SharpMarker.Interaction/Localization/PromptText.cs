namespace SharpMarker.Interaction.Localization;

/// <summary>The name prompt's labels and validation messages.</summary>
public sealed partial class PromptText
{
    public required string ANameNeedsAtLeastOneCharacter { get; init; }

    public required string NameLengthLimit { get; init; }

    public required string ValidNameHint { get; init; }

    public required string PageNameLabel { get; init; }

    public required string BoardNameLabel { get; init; }

    public required string PresetNameLabel { get; init; }

    public required string PaletteNameLabel { get; init; }

    public required string SessionNameLabel { get; init; }

    public required string TimerMinutesLabel { get; init; }

    public static PromptText English { get; } = new( )
    {
        ANameNeedsAtLeastOneCharacter = "A name needs at least one character",
        NameLengthLimit = "Names must have 1–64 characters",
        ValidNameHint = "Use a name of 1–64 characters without path separators",
        PageNameLabel = "Page name",
        BoardNameLabel = "Board name",
        PresetNameLabel = "Preset name",
        PaletteNameLabel = "Palette name",
        SessionNameLabel = "Session name",
        TimerMinutesLabel = "Timer minutes, 1 to 600"
    };

    public static PromptText SimplifiedChinese { get; } = new( )
    {
        ANameNeedsAtLeastOneCharacter = "名称至少需要 1 个字符",
        NameLengthLimit = "名称须为 1–64 个字符",
        ValidNameHint = "使用 1–64 个字符的名称，不含路径分隔符",
        PageNameLabel = "页面名称",
        BoardNameLabel = "画板名称",
        PresetNameLabel = "预设名称",
        PaletteNameLabel = "调色板名称",
        SessionNameLabel = "会话名称",
        TimerMinutesLabel = "计时器分钟数，1 到 600"
    };
}
