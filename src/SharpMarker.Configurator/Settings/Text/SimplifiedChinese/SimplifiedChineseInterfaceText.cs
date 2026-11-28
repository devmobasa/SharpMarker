using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>Simplified Chinese interface-language captions with readable recovery endonyms.</summary>
public sealed class SimplifiedChineseInterfaceText : InterfaceText
{
    public override string InUse => "使用中";

    public override string Dark => "深色";

    public override string Light => "浅色";

    public override string Auto => "自动";

    public override string DefaultAccent => "默认";

    public override string DesktopAccent => "桌面";

    public override string CustomAccent => "颜色";

    public override string Title => "界面";

    public override string Description => "界面的语言、主题、强调色和动态效果。";

    public override string LanguageLabel => "语言 / Language";

    public override string LanguageDescription => "自动跟随系统语言。可选择 English 或简体中文。";

    public override string Automatic => "自动（跟随系统语言）";

    public override string English => UiLanguageNames.EnglishEndonym;

    public override string SimplifiedChinese => UiLanguageNames.SimplifiedChineseEndonym;

    public override string OverrideExplanation => "设置 WAYSCRIBER_LANGUAGE 环境变量后，其优先级高于此选项。";

    public override string SearchKeywords => "language locale english chinese 中文 语言 简体中文 英语 区域设置 界面 系统语言";

    public override string MacPreviewUnavailable => "此 Linux 集成在 macOS 上不可用。";

    public override string ActiveOverride( string language ) => $"WAYSCRIBER_LANGUAGE 已设为“{language}”，只要该变量仍已设置，保存的选项就不会生效。";
}
