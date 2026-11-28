using System.Collections.Frozen;
using SharpMarker.Interaction.Commands;

namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseRefusalsText : RefusalsText
{
    public override IReadOnlyDictionary<RefusalReason, string> Reasons { get; }

    private static FrozenDictionary<RefusalReason, string> BuildReasons( Func<string, string> transform ) =>
        new Dictionary<RefusalReason, string>
        {
            [RefusalReason.None] = transform( "无" ),
            [RefusalReason.NoSelection] = transform( "未选择对象" ),
            [RefusalReason.SelectToolRequired] = transform( "需要选择工具" ),
            [RefusalReason.NeedTwoObjects] = transform( "需要至少两个对象" ),
            [RefusalReason.AlreadyGrouped] = transform( "已组合" ),
            [RefusalReason.NoGroup] = transform( "未选择组合" ),
            [RefusalReason.NeedText] = transform( "需要文本对象" ),
            [RefusalReason.Locked] = transform( "已锁定" ),
            [RefusalReason.NoUndo] = transform( "没有可撤销的操作" ),
            [RefusalReason.NoRedo] = transform( "没有可重做的操作" ),
            [RefusalReason.NoRepeat] = transform( "没有可重复的操作" ),
            [RefusalReason.NoPreset] = transform( "未选择预设" ),
            [RefusalReason.NotZoomed] = transform( "尚未缩放" ),
            [RefusalReason.NotTransparent] = transform( "当前不是实时桌面" ),
            [RefusalReason.ToolbarDisabled] = transform( "工具栏已禁用" ),
            [RefusalReason.CaptureDisabled] = transform( "截图已禁用" ),
            [RefusalReason.SaveDisabled] = transform( "保存已禁用" ),
            [RefusalReason.Busy] = transform( "请先完成当前操作" ),
            [RefusalReason.TextInput] = transform( "正在输入文本" ),
            [RefusalReason.ReviewOpen] = transform( "预览已打开" ),
            [RefusalReason.SceneLimit] = transform( "已达到页面上限" ),
            [RefusalReason.FirstScene] = transform( "已是第一页" ),
            [RefusalReason.LastScene] = transform( "已是最后一页" ),
            [RefusalReason.LastSceneDeletion] = transform( "不能删除最后一个页面" ),
            [RefusalReason.NoDeletedScene] = transform( "没有已删除的页面" ),
            [RefusalReason.InvalidValue] = transform( "无效值" ),
            [RefusalReason.MaxZoom] = transform( "已达到最大缩放倍数" ),
            [RefusalReason.BoardNotMoved] = transform( "画板未移动" ),
            [RefusalReason.NothingToExport] = transform( "没有可导出的内容" ),
            [RefusalReason.ChromeHidden] = transform( "界面控件已隐藏" ),
            [RefusalReason.BoardLimit] = transform( "已达到画板上限" ),
            [RefusalReason.NoDeletedBoard] = transform( "没有已删除的画板" ),
            [RefusalReason.FirstBoard] = transform( "已是第一个画板" ),
            [RefusalReason.LastBoard] = transform( "已是最后一个画板" ),
            [RefusalReason.NoBoard] = transform( "没有该画板" ),
            [RefusalReason.ToolLocked] = transform( "工具已锁定" )
        }.ToFrozenDictionary( );
}
