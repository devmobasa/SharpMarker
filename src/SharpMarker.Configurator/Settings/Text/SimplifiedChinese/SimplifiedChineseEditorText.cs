using System.Collections.Frozen;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

public sealed partial class SimplifiedChineseEditorText : EditorText
{
    public override string FollowRuntimeUndoLimit => "使用运行时撤销上限";

    public override string Unsaved => "有未保存的更改";

    public override string Saved => "所有更改已保存";

    public override string StylesConflict => "预设与颜色加载后，磁盘上的文件已更改。";

    public override string StylesBroken => "无法读取预设与颜色文件。替换将放弃其中的内容。";

    public override string StylesLabel => "预设与颜色";

    public override string AddFont => "添加";

    public override string EmptyFontCycle => "留空可禁用循环切换。";

    public override string DefaultSessionFile => "默认会话文件";

    public override string About => "关于 Wayscriber";

    public override string ResetAll => "重置为默认值";

    public override string ResetAllHelp => "将所有设置恢复为默认值。保存前不会更改磁盘上的内容。";

    public override string ResetPage => "重置此页";

    protected override string SearchPlaceholderFormat => "搜索设置（{0}）";

    public override string WindowTitle => "Wayscriber · 设置";


    public override string AutosaveNote => "自动保存设为 0 可禁用自动保存。否则，在编辑暂停达到“自动保存空闲时间”或未保存的工作达到“自动保存”时长时保存，以先到者为准。";

    public override string ContinueEditing => "继续编辑";

    public override string DiscardAndClose => "放弃并关闭";

    public override string SaveAndClose => "保存并关闭";

    public override string Settings => "设置";

    public override string SettingsSections => "设置分区";

    public override string ReloadHelp => "重新读取设置文件";

    public override string CopyPath => "复制路径";

    public override string Search => "搜索设置";

    public override string Save => "保存";

    public override string SaveAndApply => "保存并应用所有更改";

    public override string SavedFile( string file ) => $"已保存 {file}。";

    public override string Discard => "放弃";

    public override string Reload => "重新加载";

    public override string ReplaceBroken => "替换损坏的文件";

    public override string DiscardAndReload => "放弃编辑并重新加载";

    public override string Overwrite => "用我的版本替换文件";

    public override string Loading => "正在加载…";

    public override string CloseQuestion => "关闭前保存？";

    public override string ConfigConflict => "设置加载后，磁盘上的文件已更改。";

    public override string ConfigBroken => "无法读取设置文件。替换将放弃其中的内容。";

    public override string FontCatalogUnavailable => "无法加载已安装的字体；仍可使用通用回退字体";

    public override string ReadFailure => "无法重新读取设置文件。";

    public override string FixToSave => "修正后才能保存";

    public override string ShowProblem => "显示";

    public override string UnexpectedFailure => "出现错误。请保存更改，然后重新打开设置。";

    public override string DraftOffer => "上次关闭设置时有未保存的更改。是否恢复？";

    public override string Restore => "恢复";

    public override string RestoreBlocked => "请先保存或放弃当前更改。";

    public override string DragPerButton => "各按键的工具和颜色";

    public override string DefaultDrags => "左键继承；右键和中键用于菜单和平移";

    public override string DragColorPlaceholder => "当前颜色、颜色名称或 #RRGGBB";

    public override string DragHelp => "工具和可选的手势颜色";

    public override string DragColorProblem => "使用绘图颜色名称或 #RGB、#RRGGBB 或 #RRGGBBAA。";

    public override string FocusedOutput => "焦点显示器";

    public override IReadOnlyList<string> Smoothing { get; } = Array.AsReadOnly<string>( ["关", "最弱", "轻度", "中", "强", "更强", "最强"] );

    public override IReadOnlyList<string> Recognition { get; } = Array.AsReadOnly<string>( ["精确", "谨慎", "均衡", "宽松", "非常宽松"] );

    public override IReadOnlyDictionary<string, string> Drags { get; } = new Dictionary<string, string>( StringComparer.Ordinal )
    {
        [DragSettingNames.DragTool] = "普通拖动",
        [DragSettingNames.ShiftDragTool] = "Shift + 拖动",
        [DragSettingNames.CtrlDragTool] = "Ctrl + 拖动",
        [DragSettingNames.CtrlShiftDragTool] = "Ctrl + Shift + 拖动",
        [DragSettingNames.TabDragTool] = "Tab + 拖动"
    }.ToFrozenDictionary( StringComparer.Ordinal );
}
