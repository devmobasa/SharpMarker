using System.Globalization;

namespace SharpMarker.Interaction.Localization;

/// <summary>Notices and refusals from editing objects on the canvas.</summary>
public sealed partial class CanvasNoticesText
{
    public required string PickARegionOnTheLiveDesktop { get; init; }

    public required string RegionNeedsDirectCapture { get; init; }

    public required string AllDrawingsAreLockedOrInALockedGroup { get; init; }

    public required string SelectOneTextObject { get; init; }

    public required string TheLastObjectActionCannotBeRepeated { get; init; }

    public required string Rotate { get; init; }

    public required string ThisCommandIsNotAvailableInTheOverlay { get; init; }

    public required string TextKeptWaitAMomentBeforeClosing { get; init; }

    public required string Exit { get; init; }

    public required string Requested { get; init; }

    public required string ClearedOneFormat { get; init; }

    public required string ClearedManyFormat { get; init; }

    public required string UndoSuffixFormat { get; init; }

    public required string StoppedImages { get; init; }

    public required string UndoImages { get; init; }

    public required string RedoImages { get; init; }

    public string Cleared( int count, string? undo ) =>
        string.Format( CultureInfo.InvariantCulture, count == 1 ? ClearedOneFormat : ClearedManyFormat, count, UndoSuffix( undo ) );

    public string UndoSuffix( string? undo )
    {
        if ( string.IsNullOrEmpty( undo ) )
        {
            return "";
        }

        return string.Format( CultureInfo.InvariantCulture, UndoSuffixFormat, undo );
    }

    public string HistoryImages( bool stopped, bool backward )
    {
        if ( stopped )
        {
            return StoppedImages;
        }

        return backward ? UndoImages : RedoImages;
    }

    public static CanvasNoticesText English { get; } = new( )
    {
        ClearedOneFormat = "Cleared {0} drawing{1}",
        ClearedManyFormat = "Cleared {0} drawings{1}",
        UndoSuffixFormat = " · {0} to undo",
        StoppedImages = "Stopped: the next step would bring back more images than a session can hold; delete unneeded pages first",
        UndoImages = "Undo would bring back more images than a session can hold; delete unneeded pages first",
        RedoImages = "Redo would bring back more images than a session can hold; delete unneeded pages first",
        PickARegionOnTheLiveDesktop = "Pick a region on the live desktop",
        RegionNeedsDirectCapture = "Capturing a region as an image needs direct capture of this output",
        AllDrawingsAreLockedOrInALockedGroup = "All drawings are locked or in a locked group",
        SelectOneTextObject = "Select one text object",
        TheLastObjectActionCannotBeRepeated = "The last object action cannot be repeated.",
        Rotate = "Rotate",
        ThisCommandIsNotAvailableInTheOverlay = "This command is not available in the overlay",
        TextKeptWaitAMomentBeforeClosing = "Text kept · wait a moment before closing",
        Exit = "Exit",
        Requested = "Requested"
    };

    public static CanvasNoticesText SimplifiedChinese { get; } = new( )
    {
        ClearedOneFormat = "已清空 {0} 项绘图{1}",
        ClearedManyFormat = "已清空 {0} 项绘图{1}",
        UndoSuffixFormat = " · 按 {0} 撤销",
        StoppedImages = "已停止：下一步恢复的图像将超出会话上限；请先删除不需要的页面",
        UndoImages = "撤销恢复的图像将超出会话上限；请先删除不需要的页面",
        RedoImages = "重做恢复的图像将超出会话上限；请先删除不需要的页面",
        PickARegionOnTheLiveDesktop = "请在实时桌面上选择区域",
        RegionNeedsDirectCapture = "将区域截为图像需要此输出的直接截图",
        AllDrawingsAreLockedOrInALockedGroup = "所有绘图均已锁定或位于锁定的组合中",
        SelectOneTextObject = "请选择一个文本对象",
        TheLastObjectActionCannotBeRepeated = "无法重复上次对象操作。",
        Rotate = "旋转",
        ThisCommandIsNotAvailableInTheOverlay = "此命令无法在叠层中使用",
        TextKeptWaitAMomentBeforeClosing = "文本已保留 · 请稍后再关闭",
        Exit = "退出",
        Requested = "已请求"
    };
}
