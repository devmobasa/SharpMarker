using System.Collections.Frozen;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

public sealed partial class BoardsEditorText
{
    public static BoardsEditorText SimplifiedChinese { get; } = new( )
    {
        Templates = "画板模板",
        TemplatesHelp = "与内置画板 ID 相同的模板（如白板的 whiteboard）用于设置新会话中的该画板；其他模板会显示在新建画板 › 中，也可用作起始画板。",
        Name = "名称",
        NameHelp = "显示在新建画板 › 和画板面板中。",
        Id = "标识符",
        IdHelp = "用于起始画板和 --mode 的画板标识。",
        Color = "颜色",
        ColorHelp = "选择无可透出桌面。",
        Paper = "纸张",
        Spacing = "间距",
        SpacingHelp = "纸张横线或点阵之间的距离。",
        PenColor = "画笔颜色",
        PenColorHelp = "显示画板时的画笔颜色；选择无可不指定。需要设置画板颜色。",
        Contrast = "对比画笔",
        ContrastHelp = "未指定画笔颜色时，选择在画板上清晰可见的颜色；关闭则保留原画笔颜色。",
        Pinned = "已固定",
        PinnedHelp = "在画板面板中优先列出。",
        Saved = "已保存",
        SavedHelp = "页面随会话保存；关闭后，页面仅保留到叠层停止运行。",
        UnnamedTemplate = "未命名模板",
        AddTemplate = "+ 新建模板",
        DefaultModeBoard = "默认模式的画板",
        Undo = "撤销",
        BuiltIn = "内置",
        Customised = "已自定义",
        Yours = "你的模板",
        StartBoard = "起始画板",
        PreviewHelp = "使用叠层本身的纸张和画笔绘制，与从此模板新建的画板相同。",
        Customise = "自定义",
        ResetBuiltIn = "重置为内置",
        Actions = "模板操作",
        Edit = "编辑",
        Duplicate = "创建副本",
        UseStart = "用作起始画板",
        Delete = "删除…",
        DeleteTemplate = "删除模板",
        GalleryKeywords = "模板 预览 示例 复制 副本 自定义 内置 删除 起始",
        DeleteQuestionFormat = "删除“{0}”？新建画板不再提供此模板。已创建的画板保留原外观。",
        CopyNameFormat = "{0} 副本",
        NumberedCopyNameFormat = "{0} 副本 {1}",
        DuplicateIdFormat = "另一个模板使用了标识 {0}。修正前，模板保留上次可用的设置。",
        TemplateCaptionFormat = "{0} · {1}",
        UnknownBoardFormat = "{0}（无此画板）",
        RemovedFormat = "已移除“{0}”。",
        UndoRemovalFormat = "撤销移除 {0}",
        Papers = new Dictionary<string, string>( StringComparer.Ordinal )
        {
            ["plain"] = "空白",
            ["grid"] = "网格",
            ["dots"] = "点阵",
            ["lines"] = "横线",
            ["isometric-lines"] = "等距线",
            ["isometric-dots"] = "等距点阵"
        }.ToFrozenDictionary( StringComparer.Ordinal ),
        Shipped = new Dictionary<string, string>( StringComparer.Ordinal )
        {
            ["overlay"] = "透明",
            ["whiteboard"] = "白板",
            ["blackboard"] = "黑板",
            ["graph-paper"] = "方格纸",
            ["blueprint"] = "蓝图"
        }.ToFrozenDictionary( StringComparer.Ordinal ),
        Problems = new Dictionary<BoardTemplateProblem, string>
        {
            [BoardTemplateProblem.InvalidId] = "标识需要 1 到 32 个小写字母、数字或连字符，不能以连字符开头或结尾，也不能连续使用连字符。修正前，模板保留上次可用的设置。",
            [BoardTemplateProblem.InvalidName] = "名称需要 1 到 64 个字符。修正前，模板保留上次可用的设置。",
            [BoardTemplateProblem.InvalidColor] = "颜色为 #rrggbb 或 #rrggbbaa，留空表示无颜色。修正前，模板保留上次可用的设置。",
            [BoardTemplateProblem.InvalidPenColor] = "画笔颜色为 #rrggbb 或 #rrggbbaa，留空表示无颜色。修正前，模板保留上次可用的设置。",
            [BoardTemplateProblem.UnknownPaper] = "纸张为 plain、grid、dots、lines、isometric-lines 或 isometric-dots。修正前，模板保留上次可用的设置。",
            [BoardTemplateProblem.InvalidSpacing] = "间距为 8 到 200。修正前，模板保留上次可用的设置。",
            [BoardTemplateProblem.PenNeedsBoardColor] = "指定画笔颜色需要先设置画板颜色；透出桌面的画板会保留原画笔颜色。修正前，模板保留上次可用的设置。",
            [BoardTemplateProblem.InvalidDesktopBoard] = "实时桌面的画板不设置颜色，且使用空白纸张。修正前，模板保留上次可用的设置。"
        }.ToFrozenDictionary( )
    };
}
