using System.Collections.Frozen;
using System.Globalization;
using SharpMarker.Domain;
using ProtocolNames = SharpMarker.Interaction.Names.ProtocolNames;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Localization;

public sealed class MenuText
{
    public required IReadOnlyDictionary<string, string> Panes { get; init; }

    public required IReadOnlyDictionary<BoardId, string> BoardTemplates { get; init; }

    public required string Rename { get; init; }

    public required string EditBoard { get; init; }

    public required string DuplicateBoard { get; init; }

    public required string Unpin { get; init; }

    public required string PinToTop { get; init; }

    public required string MoveUp { get; init; }

    public required string MoveDown { get; init; }

    public required string DeleteMore { get; init; }

    public required string Duplicate { get; init; }

    public required string MoveEarlier { get; init; }

    public required string MoveLater { get; init; }

    public required string Delete { get; init; }

    public required string DeleteEmptyFormat { get; init; }

    public required string DeletePageFormat { get; init; }

    public required string DeletePagesFormat { get; init; }

    public string DeleteBoard( string name, int pages )
    {
        if ( pages == 0 )
        {
            return string.Format( CultureInfo.InvariantCulture, DeleteEmptyFormat, name );
        }

        return string.Format( CultureInfo.InvariantCulture, pages == 1 ? DeletePageFormat : DeletePagesFormat, name, pages );
    }

    public static MenuText English { get; } = new( )
    {
        Panes = new Dictionary<string, string>( StringComparer.Ordinal )
        {
            [TokenNames.Tool] = "Tool",
            [TokenNames.Selection] = "Selection",
            [TokenNames.Background] = "Board",
            [TokenNames.Present] = "Presentation",
            [TokenNames.Zoom] = "Zoom",
            [TokenNames.Scenes] = "Pages",
            [TokenNames.Insert] = "Insert",
            [TokenNames.Share] = "Share",
            [TokenNames.Session] = "Sessions",
            [ProtocolNames.NewBoard] = "New board",
            [ProtocolNames.MovePage] = "Move to board",
            [ProtocolNames.CopyPage] = "Copy to board",
            [ProtocolNames.MenuView] = "View",
            [ProtocolNames.MenuRecord] = "Recording and replay"
        }.ToFrozenDictionary( StringComparer.Ordinal ),
        BoardTemplates = SharpMarker.Domain.BoardTemplates.Definitions.ToFrozenDictionary( board => board.Id, board => board.Name ),
        Rename = "Rename…",
        EditBoard = "Edit board…",
        DuplicateBoard = "Duplicate board",
        Unpin = "Unpin",
        PinToTop = "Pin to the top",
        MoveUp = "Move up",
        MoveDown = "Move down",
        DeleteMore = "Delete…",
        Duplicate = "Duplicate",
        MoveEarlier = "Move earlier",
        MoveLater = "Move later",
        Delete = "Delete",
        DeleteEmptyFormat = "Delete {0}",
        DeletePageFormat = "Delete {0} and its page",
        DeletePagesFormat = "Delete {0} and its {1} pages"
    };

    public static MenuText SimplifiedChinese { get; } = new( )
    {
        Panes = new Dictionary<string, string>( StringComparer.Ordinal )
        {
            [TokenNames.Tool] = "工具",
            [TokenNames.Selection] = "选区",
            [TokenNames.Background] = "画板",
            [TokenNames.Present] = "演示",
            [TokenNames.Zoom] = "缩放",
            [TokenNames.Scenes] = "页面",
            [TokenNames.Insert] = "插入",
            [TokenNames.Share] = "分享",
            [TokenNames.Session] = "会话",
            [ProtocolNames.NewBoard] = "新建画板",
            [ProtocolNames.MovePage] = "移至画板",
            [ProtocolNames.CopyPage] = "复制到画板",
            [ProtocolNames.MenuView] = "视图",
            [ProtocolNames.MenuRecord] = "录制与回放"
        }.ToFrozenDictionary( StringComparer.Ordinal ),
        BoardTemplates = new Dictionary<BoardId, string>
        {
            [SharpMarker.Domain.BoardTemplates.Whiteboard.Id] = "白板",
            [SharpMarker.Domain.BoardTemplates.Blackboard.Id] = "黑板",
            [SharpMarker.Domain.BoardTemplates.GraphPaper.Id] = "方格纸",
            [SharpMarker.Domain.BoardTemplates.Blueprint.Id] = "蓝图"
        }.ToFrozenDictionary( ),
        Rename = "重命名…",
        EditBoard = "编辑画板…",
        DuplicateBoard = "复制画板",
        Unpin = "取消固定",
        PinToTop = "固定到顶部",
        MoveUp = "上移",
        MoveDown = "下移",
        DeleteMore = "删除…",
        Duplicate = "创建副本",
        MoveEarlier = "向前",
        MoveLater = "向后",
        Delete = "删除",
        DeleteEmptyFormat = "删除 {0}",
        DeletePageFormat = "删除 {0} 及其页面",
        DeletePagesFormat = "删除 {0} 及其 {1} 个页面"
    };
}
