using System.Collections.Frozen;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

public sealed class SimplifiedChineseBoardsEditorText : BoardsEditorText
{
    public override string Templates => "画板模板";

    public override string TemplatesHelp => "与内置画板 ID 相同的模板（如白板的 whiteboard）用于设置新会话中的该画板；其他模板会显示在新建画板 › 中，也可用作起始画板。";

    public override string Name => "名称";

    public override string NameHelp => "显示在新建画板 › 和画板面板中。";

    public override string Id => "标识符";

    public override string IdHelp => "用于起始画板和 --mode 的画板标识。";

    public override string Color => "颜色";

    public override string ColorHelp => "选择无可透出桌面。";

    public override string Paper => "纸张";

    public override string Spacing => "间距";

    public override string SpacingHelp => "纸张横线或点阵之间的距离。";

    public override string PenColor => "画笔颜色";

    public override string PenColorHelp => "显示画板时的画笔颜色；选择无可不指定。需要设置画板颜色。";

    public override string Contrast => "对比画笔";

    public override string ContrastHelp => "未指定画笔颜色时，选择在画板上清晰可见的颜色；关闭则保留原画笔颜色。";

    public override string Pinned => "已固定";

    public override string PinnedHelp => "在画板面板中优先列出。";

    public override string Saved => "已保存";

    public override string SavedHelp => "页面随会话保存；关闭后，页面仅保留到叠层停止运行。";

    public override string UnnamedTemplate => "未命名模板";

    public override string AddTemplate => "+ 新建模板";

    public override string DefaultModeBoard => "默认模式的画板";

    public override string Undo => "撤销";

    public override string BuiltIn => "内置";

    public override string Customised => "已自定义";

    public override string Yours => "你的模板";

    public override string StartBoard => "起始画板";

    public override string PreviewHelp => "使用叠层本身的纸张和画笔绘制，与从此模板新建的画板相同。";

    public override string Customise => "自定义";

    public override string ResetBuiltIn => "重置为内置";

    public override string Actions => "模板操作";

    public override string Edit => "编辑";

    public override string Duplicate => "创建副本";

    public override string UseStart => "用作起始画板";

    public override string Delete => "删除…";

    public override string DeleteTemplate => "删除模板";

    public override string GalleryKeywords => "模板 预览 示例 复制 副本 自定义 内置 删除 起始";

    public override string DeleteQuestion( string name ) => $"删除“{name}”？新建画板不再提供此模板。已创建的画板保留原外观。";

    public override string CopyName( string name, int number ) => number == 1 ? $"{name} 副本" : $"{name} 副本 {number}";

    public override IReadOnlyDictionary<string, string> Papers { get; } = new Dictionary<string, string>( StringComparer.Ordinal )
    {
        ["plain"] = "空白",
        ["grid"] = "网格",
        ["dots"] = "点阵",
        ["lines"] = "横线",
        ["isometric-lines"] = "等距线",
        ["isometric-dots"] = "等距点阵"
    }.ToFrozenDictionary( StringComparer.Ordinal );

    public override IReadOnlyDictionary<string, string> Shipped { get; } = new Dictionary<string, string>( StringComparer.Ordinal )
    {
        ["overlay"] = "透明",
        ["whiteboard"] = "白板",
        ["blackboard"] = "黑板",
        ["graph-paper"] = "方格纸",
        ["blueprint"] = "蓝图"
    }.ToFrozenDictionary( StringComparer.Ordinal );

    public override IReadOnlyDictionary<BoardTemplateProblem, string> Problems { get; } = new Dictionary<BoardTemplateProblem, string>
    {
        [BoardTemplateProblem.InvalidId] = "标识需要 1 到 32 个小写字母、数字或连字符，不能以连字符开头或结尾，也不能连续使用连字符。修正前，模板保留上次可用的设置。",
        [BoardTemplateProblem.InvalidName] = "名称需要 1 到 64 个字符。修正前，模板保留上次可用的设置。",
        [BoardTemplateProblem.InvalidColor] = "颜色为 #rrggbb 或 #rrggbbaa，留空表示无颜色。修正前，模板保留上次可用的设置。",
        [BoardTemplateProblem.InvalidPenColor] = "画笔颜色为 #rrggbb 或 #rrggbbaa，留空表示无颜色。修正前，模板保留上次可用的设置。",
        [BoardTemplateProblem.UnknownPaper] = "纸张为 plain、grid、dots、lines、isometric-lines 或 isometric-dots。修正前，模板保留上次可用的设置。",
        [BoardTemplateProblem.InvalidSpacing] = "间距为 8 到 200。修正前，模板保留上次可用的设置。",
        [BoardTemplateProblem.PenNeedsBoardColor] = "指定画笔颜色需要先设置画板颜色；透出桌面的画板会保留原画笔颜色。修正前，模板保留上次可用的设置。",
        [BoardTemplateProblem.InvalidDesktopBoard] = "实时桌面的画板不设置颜色，且使用空白纸张。修正前，模板保留上次可用的设置。"
    }.ToFrozenDictionary( );

    public override string DuplicateId( string id ) => $"另一个模板使用了标识 {id}。修正前，模板保留上次可用的设置。";

    public override string TemplateCaption( string id, string paper ) => $"{id} · {paper}";

    public override string UnknownBoard( string id ) => $"{id}（无此画板）";

    public override string Removed( string name ) => $"已移除“{name}”。";

    public override string UndoRemoval( string name ) => $"撤销移除 {name}";
}
