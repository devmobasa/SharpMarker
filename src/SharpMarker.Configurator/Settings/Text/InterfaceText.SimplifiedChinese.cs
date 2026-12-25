namespace SharpMarker.Configurator;

public sealed partial class InterfaceText
{
    public static InterfaceText SimplifiedChinese { get; } = new( )
    {
        InUse = "使用中",
        Dark = "深色",
        Light = "浅色",
        Auto = "自动",
        DefaultAccent = "默认",
        DesktopAccent = "桌面",
        CustomAccent = "颜色",
        Title = "界面",
        Description = "界面的语言、主题、强调色和动态效果。",
        LanguageLabel = "语言 / Language",
        LanguageDescription = "自动跟随系统语言。可选择 English 或简体中文。",
        Automatic = "自动（跟随系统语言）",
        OverrideExplanation = "设置 WAYSCRIBER_LANGUAGE 环境变量后，其优先级高于此选项。",
        SearchKeywords = "language locale english chinese 中文 语言 简体中文 英语 区域设置 界面 系统语言",
        MacPreviewUnavailable = "此 Linux 集成在 macOS 上不可用。",
        ActiveOverrideFormat = "WAYSCRIBER_LANGUAGE 已设为“{0}”，只要该变量仍已设置，保存的选项就不会生效。"
    };
}
