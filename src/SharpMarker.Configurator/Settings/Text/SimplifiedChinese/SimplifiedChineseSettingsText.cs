using System.Collections.Frozen;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>The Simplified Chinese setting captions, descriptions and units for an immutable text snapshot.</summary>
public sealed partial class SimplifiedChineseSettingsText : SettingsText
{
    public SimplifiedChineseSettingsText( )
    {
        var touch = new SimplifiedChineseTouchSettingsText( );

        CaptionEntries = Captions
            .Concat( touch.Captions )
            .Concat( new SimplifiedChineseMessageSettingsText( ).Captions )
            .ToFrozenDictionary( StringComparer.Ordinal );

        SectionEntries = Sections
            .Concat( touch.Sections )
            .ToFrozenDictionary( StringComparer.Ordinal );

        SettingEntries = AllSettings( )
            .Concat( touch.Settings )
            .Concat( new SimplifiedChineseMessageSettingsText( ).Settings )
            .ToFrozenDictionary( StringComparer.Ordinal );

        GroupEntries = GroupCaptions.ToFrozenDictionary( StringComparer.Ordinal );
    }

    public override string BackgroundNote => "服务设置默认会启用并启动 Wayscriber。仅安装服务不会启用或启动服务。" +
        "移除时会停止并禁用受管理的服务，并撤销其文件。非受管理的服务单元会拒绝安装。" +
        "现有桌面条目会先备份；已编辑的文件会拒绝移除。安装有改动的集成文件前，请先移除旧文件。" +
        "桌面条目为桌面门户提供应用 Id wayscriber。不会写入任何合成器配置。";

    public override string AttachedServiceRemoval => "要移除服务，请关闭此设置窗口，然后在终端运行 wayscriber --remove-service，" +
        "或打开独立配置器。停止服务可能会在撤销完成前关闭由该服务打开的设置窗口。";

    public override IReadOnlyDictionary<string, string> CaptionEntries { get; }

    public override IReadOnlyDictionary<string, SectionText> SectionEntries { get; }

    public override IReadOnlyDictionary<string, SettingText> SettingEntries { get; }

    public override IReadOnlyDictionary<string, string> GroupEntries { get; }

    private static readonly IReadOnlyDictionary<string, string> GroupCaptions = new Dictionary<string, string>( StringComparer.Ordinal )
    {
        [UiLanguageNames.Section] = "界面",
        [SettingsGroupIds.Overlay] = "叠层",
        [SettingsGroupIds.Drawing] = "绘图",
        [SettingsGroupIds.Output] = "输出",
        [SettingsGroupIds.Shortcuts] = "快捷键",
        [SettingsGroupIds.System] = "系统",
        [SettingsGroupIds.More] = "更多"
    };

    private static Dictionary<string, SettingText> AllSettings( )
    {
        var result = new Dictionary<string, SettingText>( Settings, StringComparer.Ordinal );
        var settings = HelpSettings
            .Concat( StatusSettings )
            .Concat( ZoomSettings );
        foreach ( var pair in settings )
        {
            result[TokenNames.Overlay + ConfiguratorFieldNames.Separator + pair.Key] = pair.Value;
        }

        foreach ( var (key, keywords) in Keywords )
        {
            result[key] = result[key] with { Keywords = keywords };
        }

        return result;
    }
}
