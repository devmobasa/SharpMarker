using System.Collections.Frozen;
using System.Globalization;
using SharpMarker.Domain;
using ProtocolNames = SharpMarker.Interaction.Names.ProtocolNames;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Localization;

public sealed class SimplifiedChineseMenuText : MenuText
{
    private readonly string _deleteEmpty;

    private readonly string _deletePage;

    private readonly string _deletePages;

    public SimplifiedChineseMenuText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        var panes = new Dictionary<string, string>( StringComparer.Ordinal )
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
            [ProtocolNames.CopyPage] = "复制到画板"
        };
        Panes = panes.ToFrozenDictionary( pair => pair.Key, pair => transform( pair.Value ), StringComparer.Ordinal );
        BoardTemplates = new Dictionary<BoardId, string>
        {
            [SharpMarker.Domain.BoardTemplates.Whiteboard.Id] = transform( "白板" ),
            [SharpMarker.Domain.BoardTemplates.Blackboard.Id] = transform( "黑板" ),
            [SharpMarker.Domain.BoardTemplates.GraphPaper.Id] = transform( "方格纸" ),
            [SharpMarker.Domain.BoardTemplates.Blueprint.Id] = transform( "蓝图" )
        }.ToFrozenDictionary( );
        SearchAllCommands = transform( "搜索所有命令…" );
        Rename = transform( "重命名…" );
        EditBoard = transform( "编辑画板…" );
        DuplicateBoard = transform( "复制画板" );
        Unpin = transform( "取消固定" );
        PinToTop = transform( "固定到顶部" );
        MoveUp = transform( "上移" );
        MoveDown = transform( "下移" );
        DeleteMore = transform( "删除…" );
        Duplicate = transform( "创建副本" );
        MoveEarlier = transform( "向前" );
        MoveLater = transform( "向后" );
        UseBoardAppearance = transform( "使用画板外观" );
        Delete = transform( "删除" );
        _deleteEmpty = transform( "删除 {0}" );
        _deletePage = transform( "删除 {0} 及其页面" );
        _deletePages = transform( "删除 {0} 及其 {1} 个页面" );
    }

    public override IReadOnlyDictionary<string, string> Panes { get; }

    public override IReadOnlyDictionary<BoardId, string> BoardTemplates { get; }

    public override string SearchAllCommands { get; }

    public override string Rename { get; }

    public override string EditBoard { get; }

    public override string DuplicateBoard { get; }

    public override string Unpin { get; }

    public override string PinToTop { get; }

    public override string MoveUp { get; }

    public override string MoveDown { get; }

    public override string DeleteMore { get; }

    public override string Duplicate { get; }

    public override string MoveEarlier { get; }

    public override string MoveLater { get; }

    public override string UseBoardAppearance { get; }

    public override string Delete { get; }

    public override string DeleteBoard( string name, int pages )
    {
        if ( pages == 0 )
        {
            return string.Format( CultureInfo.InvariantCulture, _deleteEmpty, name );
        }

        return string.Format( CultureInfo.InvariantCulture, pages == 1 ? _deletePage : _deletePages, name, pages );
    }
}
