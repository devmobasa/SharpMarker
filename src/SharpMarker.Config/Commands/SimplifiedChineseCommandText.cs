using System.Collections.Frozen;
using System.Globalization;

namespace SharpMarker.Config;

/// <summary>Immutable Simplified Chinese display metadata keyed by the canonical command identities.</summary>
public sealed partial class SimplifiedChineseCommandText : CommandText
{
    public SimplifiedChineseCommandText( )
    {
        var captions = InteractionCaptions( )
            .Concat( StyleAndSessionCaptions( ) )
            .Concat( SmallCommandCaptions( ) )
            .Concat( PresetSlotCaptions( ) )
            .Concat( PaletteCaptions( ) );

        Entries = WithToggleLabels( captions )
            .ToFrozenDictionary( );
    }

    public override IReadOnlyDictionary<CommandId, CommandCaption> Entries { get; }

    private static Dictionary<CommandId, CommandCaption> SmallCommandCaptions( ) => new( )
    {
        [new( CommandIds.AppFocusNextOutput )] = new( "下一个显示器", AppCategory, "显示器 屏幕 输出 移动 切换 下一个" ),
        [new( CommandIds.AppFocusPrevOutput )] = new( "上一个显示器", AppCategory, "显示器 屏幕 输出 移动 切换 上一个" ),
        [new( CommandIds.BoardsSwitchRecent )] = new( "最近的画板", BoardsCategory, "切换 返回 上次 最近 画板" ),
        [new( CommandIds.AppOpenCaptureFolder )] = new( "打开截图文件夹", AppCategory, "截图 保存 目录 文件管理器 文件夹 打开" ),
        [new( CommandIds.AppOpenConfiguratorKeybindings )] = new( "编辑快捷键…", AppCategory, "设置 重新绑定 快捷键 绑定 热键 编辑" ),
        [new( CommandIds.AppOpenConfiguratorBoards )] = new( "编辑画板默认值…", AppCategory, "设置 画板 模板 默认值 编辑" ),
        [new( CommandIds.AppOpenConfiguratorPresets )] = new( "编辑预设与颜色…", AppCategory, "设置 预设 快捷颜色 调色板 槽位 样式 编辑" ),
        [new( CommandIds.AppOpenConfiguratorOnboardingHints )] = new( "提示设置…", AppCategory, "设置 新手引导 提示 指引" ),
        [new( CommandIds.AppOpenWhatsNew )] = new( "更新内容…", AppCategory, "新功能 更新 版本 发布 发行 说明" ),
        [new( CommandIds.AppOpenInputHudSettings )] = new( "输入提示设置…", AppCategory, "设置 输入提示 按键 击键 点击 录屏 位置 时长 淡出 字号" ),
        [new( CommandIds.AppOpenClickHighlightSettings )] = new( "点击高亮设置…", AppCategory, "设置 点击高亮 点击 圆环 指针 半径 颜色 时长" ),
        [new( CommandIds.AppOpenSessionSettings )] = new( "会话设置…", AppCategory, "设置 会话 保存 恢复 自动保存 备份" ),
        [new( CommandIds.AppInterfaceLanguage )] = new( "界面语言…", AppCategory, "语言 区域设置 中文 简体中文 界面" ),
        [new( CommandIds.ToolResetDefaults )] = new( "重置工具默认值", ToolsCategory, "清除 已保存 工具 状态 配置 默认值 颜色 大小 选项 重置" ),
        [new( CommandIds.StyleIncreasePenSmoothing )] = new( "增加笔迹平滑", StyleCategory, "笔感 平滑 稳定 抖动 笔画 增加" ),
        [new( CommandIds.StyleDecreasePenSmoothing )] = new( "减少笔迹平滑", StyleCategory, "笔感 平滑 原样 笔画 减少" ),
        [new( CommandIds.StyleIncreaseShapeRecognitionSensitivity )] = new( "放宽形状识别", StyleCategory, "笔感 形状笔 形状识别 灵敏度 宽松 粗略 增加" ),
        [new( CommandIds.StyleDecreaseShapeRecognitionSensitivity )] = new( "收紧形状识别", StyleCategory, "笔感 形状笔 形状识别 灵敏度 精确 严格 减少" ),
        [new( CommandIds.StyleToggleFill )] = new( "填充", StyleCategory, "切换 填充 实心 形状 内部 矩形 椭圆 多边形" ),
        [new( CommandIds.ShareCopyAndSaveCanvasPng )] = new( "复制并保存画布 PNG", ShareCategory, "导出 画布 PNG 图像 剪贴板 文件 复制 保存" ),
        [new( CommandIds.PresentRenderProfileNext )] = new( "下一个颜色配置", PresentCategory, "渲染 颜色 配置 循环 下一个" ),
        [new( CommandIds.PresentRenderProfilePrevious )] = new( "上一个颜色配置", PresentCategory, "渲染 颜色 配置 循环 上一个" ),
        [new( CommandIds.PresentRenderProfileOff )] = new( "关闭颜色配置", PresentCategory, "渲染 颜色 配置 常规 关闭" ),
        [new( CommandIds.AppShowActivity )] = new( "显示活动", AppCategory, "后台 工作 历史 进度 操作 通知" ),
        [new( CommandIds.AppReportProblem )] = new( "报告问题", AppCategory, "问题 错误 诊断 截图 日志 支持" ),
        [new( CommandIds.AppCopyDebugInfo )] = new( "复制调试信息", AppCategory, "诊断 调试 问题 错误 支持 排查 版本 协议 剪贴板 复制" ),
        [new( CommandIds.AppOpenLogFolder )] = new( "打开日志文件夹", AppCategory, "诊断 日志 文件 文件夹 目录 排查" )
    };

    private static IEnumerable<KeyValuePair<CommandId, CommandCaption>> PresetSlotCaptions( )
    {
        for ( var number = 1; number <= PresetSlotCommands.Count; number++ )
        {
            var apply = string.Format( CultureInfo.InvariantCulture, "应用预设 {0}", number );
            var save = string.Format( CultureInfo.InvariantCulture, "保存预设 {0}", number );
            var clear = string.Format( CultureInfo.InvariantCulture, "清除预设 {0}", number );

            yield return new( new( PresetSlotCommands.Apply( number ) ), new( apply, StyleCategory, "编号 工具 预设 槽位 快照" ) );
            yield return new( new( PresetSlotCommands.Save( number ) ), new( save, StyleCategory, "编号 工具 预设 槽位 快照" ) );
            yield return new( new( PresetSlotCommands.Clear( number ) ), new( clear, StyleCategory, "编号 工具 预设 槽位 快照" ) );
        }
    }

    private const string AppCategory = "应用";

    private const string BoardsCategory = "画板";

    private const string EditCategory = "编辑";

    private const string InputCategory = "输入";

    private const string PagesCategory = "页面";

    private const string PresentCategory = "演示";

    private const string SessionCategory = "会话";

    private const string ShareCategory = "分享";

    private const string StyleCategory = "样式";

    private const string ToolbarCategory = "工具栏";

    private const string ToolsCategory = "工具";

    private const string ZoomCategory = "缩放";
}
