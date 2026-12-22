using System.Globalization;

namespace SharpMarker.Interaction.Localization;

public sealed class SimplifiedChineseHostRecoveryText : HostRecoveryText
{
    private readonly string _willRetry;

    private readonly string _defaultSessionUnavailable;

    private readonly string _defaultSessionUnusable;

    private readonly string _unavailable;

    private readonly string _earlierInRecent;

    private readonly string _earlierKept;

    private readonly string _notSaved;

    private readonly string _earlierArchived;

    public SimplifiedChineseHostRecoveryText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        Ready = transform( "自动恢复已就绪。" );
        ProfileUnavailable = transform( "Windows 配置文件夹不可用，无法使用会话文件和自动恢复。" );
        Restoring = transform( "正在恢复上次的绘图…" );
        _willRetry = transform( "{0} 自动恢复将重试。" );
        WaitingForSettings = transform( "正在等待可读取的 Windows 设置，以确定默认会话文件。" );
        _defaultSessionUnavailable = transform( "默认会话文件不可用。请在设置中检查其位置。{0}" );
        _defaultSessionUnusable = transform( "无法使用默认会话文件。请检查其位置和权限。{0}" );
        DefaultSessionOwned = transform( "另一个实例正在使用默认会话文件。请先在该实例中关闭它。" );
        _unavailable = transform( "自动恢复不可用。请保存绘图以保留您的工作。{0}" );
        EarlierWillBeArchived = transform( "保存新的恢复内容之前，将先存档之前的未保存绘图。" );
        Recovered = transform( "已恢复未保存的绘图。" );
        ReopenedDrawing = transform( "已重新打开上次的绘图。选择“绘制”即可显示。" );
        ReopenedSession = transform( "已重新打开保存的会话。选择“绘制”即可显示。" );
        _earlierInRecent = transform( "{0} 之前的默认绘图可在最近会话中找到：{1}。" );
        _earlierKept = transform( "{0} 之前的默认绘图仍保留在恢复副本中。{1}" );
        _notSaved = transform( "无法保存恢复副本。请使用“保存绘图”。{0}" );
        _earlierArchived = transform( "之前的绘图已存档为 {0}。已保存新的恢复副本。" );
        CopySaved = transform( "已自动保存恢复副本。“保存绘图”会更新您命名的文件。" );
        SaveWhileBusy = transform( "无法保存会话：请先完成当前的文件操作或对话框，然后重试。" );
        UntitledSession = transform( "未命名" );
        StoreOwned = transform( "另一个实例正在使用恢复文件。" );
    }

    public override string Ready { get; }

    public override string ProfileUnavailable { get; }

    public override string Restoring { get; }

    public override string WillRetry( string reason ) => string.Format( CultureInfo.InvariantCulture, _willRetry, reason );

    public override string WaitingForSettings { get; }

    public override string DefaultSessionUnavailable( string reason ) => string.Format( CultureInfo.InvariantCulture, _defaultSessionUnavailable, reason );

    public override string DefaultSessionUnusable( string reason ) => string.Format( CultureInfo.InvariantCulture, _defaultSessionUnusable, reason );

    public override string DefaultSessionOwned { get; }

    public override string Unavailable( string reason ) => string.Format( CultureInfo.InvariantCulture, _unavailable, reason );

    public override string EarlierWillBeArchived { get; }

    public override string Recovered { get; }

    public override string ReopenedDrawing { get; }

    public override string ReopenedSession { get; }

    public override string EarlierInRecent( string status, string file ) => string.Format( CultureInfo.InvariantCulture, _earlierInRecent, status, file );

    public override string EarlierKept( string status, string reason ) => string.Format( CultureInfo.InvariantCulture, _earlierKept, status, reason );

    public override string NotSaved( string reason ) => string.Format( CultureInfo.InvariantCulture, _notSaved, reason );

    public override string EarlierArchived( string file ) => string.Format( CultureInfo.InvariantCulture, _earlierArchived, file );

    public override string CopySaved { get; }

    public override string SaveWhileBusy { get; }

    public override string UntitledSession { get; }

    public override string StoreOwned { get; }
}
