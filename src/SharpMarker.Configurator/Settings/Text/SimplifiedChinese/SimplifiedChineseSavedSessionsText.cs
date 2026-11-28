using System.Globalization;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Configurator;

public sealed class SimplifiedChineseSavedSessionsText : SavedSessionsText
{
    private readonly string _times;

    private readonly string _noSavedFiles;

    private readonly string[] _artifactWords;

    private readonly string _artifacts;

    private readonly string _bytes;

    private readonly string _kibibytes;

    private readonly string _mebibytes;

    private readonly string _confirmPrompt;

    private readonly string _confirmToolsPrompt;

    private readonly string _clearedTools;

    private readonly string _renamed;

    private readonly string _forgot;

    private readonly string _duplicated;

    private readonly string _moved;

    private readonly string _cleared;

    private readonly string _nothingSaved;

    private readonly string _revealed;

    private readonly string _folderMissing;

    private readonly string _revealFailed;

    private readonly string _partial;

    private readonly string _unconfirmedPublication;

    public SimplifiedChineseSavedSessionsText( Func<string, string>? transform = null ) : base( transform, ErrorCaptions )
    {
        transform ??= static value => value;
        Title = transform( "已存会话" );
        Refresh = transform( "刷新" );
        Hint = transform( "“重命名”“显示文件”和“移除记录”只更改最近列表。“清空已存数据”会先在会话旁保留恢复副本，再删除其文件。" );
        Loading = transform( "正在加载会话…" );
        Empty = transform( "最近列表中还没有命名会话。" );
        Working = transform( "正在处理…" );
        DisplayName = transform( "显示名称" );
        SaveName = transform( "保存名称" );
        DuplicateTarget = transform( "副本目标路径" );
        Duplicate = transform( "创建副本" );
        MoveTarget = transform( "移动目标路径" );
        Move = transform( "移动" );
        Reveal = transform( "显示文件" );
        Forget = transform( "移除记录" );
        Clear = transform( "清空已存数据" );
        ClearTools = transform( "清空工具状态" );
        ConfirmClear = transform( "确认清空" );
        Cancel = transform( "取消" );
        Never = transform( "从不" );
        _times = transform( "创建于 {0} · 上次打开 {1} · 上次保存 {2}" );
        _noSavedFiles = transform( "没有已存文件" );
        _artifactWords = [transform( "主文件" ), transform( "备份" ), transform( "损坏副本" ), transform( "图像" )];
        _artifacts = transform( "{0} · {1}" );
        _bytes = transform( "{0} B" );
        _kibibytes = transform( "{0:0.0} KiB" );
        _mebibytes = transform( "{0:0.0} MiB" );
        _confirmPrompt = transform( "清空 {0} 的已存数据？会在其旁保留恢复副本。" );
        _confirmToolsPrompt = transform( "将 {0} 的已存工具重置为配置默认值？画板、页面和历史记录将保留。" );
        _clearedTools = transform( "已重置 {0} 的已存工具；画板、页面和历史记录已保留。" );
        _renamed = transform( "已将会话重命名为 {0}。" );
        _forgot = transform( "已从最近列表中移除 {0}；未更改任何文件。" );
        _duplicated = transform( "已将 {0} 复制为 {1}。" );
        _moved = transform( "已将 {0} 移动到 {1}。" );
        _cleared = transform( "已清空 {0} 的已存数据；恢复副本为 {1}。" );
        _nothingSaved = transform( "未找到 {0} 的已存数据。" );
        _revealed = transform( "已为 {0} 打开文件夹。" );
        _folderMissing = transform( "会话文件夹不存在：{0}" );
        _revealFailed = transform( "无法打开 {0} 的文件夹。" );
        _partial = transform( "{0} 部分清理或最近列表更新未完成。" );
        _unconfirmedPublication = transform( "文件已更改，但可能未持久保存。请在重试前检查已保存的副本：{0}" );
    }

    public override string Title { get; }

    public override string Refresh { get; }

    public override string Hint { get; }

    public override string Loading { get; }

    public override string Empty { get; }

    public override string Working { get; }

    public override string DisplayName { get; }

    public override string SaveName { get; }

    public override string DuplicateTarget { get; }

    public override string Duplicate { get; }

    public override string MoveTarget { get; }

    public override string Move { get; }

    public override string Reveal { get; }

    public override string Forget { get; }

    public override string Clear { get; }

    public override string ClearTools { get; }

    public override string ConfirmClear { get; }

    public override string Cancel { get; }

    public override string Never { get; }

    public override string Times( string created, string opened, string saved ) => Format( _times, created, opened, saved );

    public override string Artifacts( SessionArtifacts artifacts )
    {
        if ( !artifacts.Any )
        {
            return _noSavedFiles;
        }

        return ArtifactList( artifacts, _artifactWords, "、", _artifacts, ByteCount( artifacts.Bytes, _bytes, _kibibytes, _mebibytes ) );
    }

    public override string ConfirmPrompt( string name ) => Format( _confirmPrompt, name );

    public override string ConfirmToolsPrompt( string name ) => Format( _confirmToolsPrompt, name );

    public override string ClearedTools( string name ) => Format( _clearedTools, name );

    public override string Renamed( string name ) => Format( _renamed, name );

    public override string Forgot( string name ) => Format( _forgot, name );

    public override string Duplicated( string name, string path ) => Format( _duplicated, name, path );

    public override string Moved( string name, string path ) => Format( _moved, name, path );

    public override string Cleared( string name, string recovery ) => Format( _cleared, name, recovery );

    public override string NothingSaved( string name ) => Format( _nothingSaved, name );

    public override string Revealed( string name ) => Format( _revealed, name );

    public override string FolderMissing( string folder ) => Format( _folderMissing, folder );

    public override string RevealFailed( string name ) => Format( _revealFailed, name );

    public override string Partial( string message ) => Format( _partial, message );

    public override string UnconfirmedPublication( string path ) => Format( _unconfirmedPublication, path );

    private static string Format( string format, params object[] values ) => string.Format( CultureInfo.InvariantCulture, format, values );

    private static readonly Dictionary<SessionLibraryError, string> ErrorCaptions = new( )
    {
        [SessionLibraryError.NotInCatalogue] = "会话已不在最近列表中。",
        [SessionLibraryError.InUse] = "Wayscriber 正在使用此会话或其目标；请先在那里关闭。",
        [SessionLibraryError.InvalidName] = "使用 1–64 个字符且不含控制字符的名称。",
        [SessionLibraryError.InvalidTarget] = "请选择其他目标，并确保其文件夹已存在。",
        [SessionLibraryError.DestinationExists] = "该目标已存在会话。",
        [SessionLibraryError.Missing] = "会话文件缺失。",
        [SessionLibraryError.Unreadable] = "已存会话或其图像已损坏或缺失；已保持原样。",
        [SessionLibraryError.TooLarge] = "会话文件将超出会话设置中的“最大文件大小”。",
        [SessionLibraryError.Failed] = "无法更改会话文件。",
        [SessionLibraryError.CatalogueFailed] = "无法读写最近列表。"
    };
}
