namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseSessionsText : SessionsText
{
    public SimplifiedChineseSessionsText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        _forget = transform( "移除最近记录 · {0}" );
        _recent = transform( "打开最近会话 · {0}" );
        _title = transform( "会话 · {0}" );
        NoRecent = transform( "没有最近会话 · Escape 关闭" );
        EscapeClose = transform( "Escape 关闭" );
        _unsaved = transform( "尚未保存" );
        _saved = transform( "已保存于 {0}" );
        _page = transform( "{0} 页 · {1}{2}" );
        _pages = transform( "{0} 页 · {1}{2}" );
        _kib = transform( " · {0} KiB 图像" );
        _mb = transform( " · {0:0.0} MB 图像" );
        CloseManageSessionsFirst = transform( "请先关闭“管理会话”" );
        New = transform( "新建…" );
        Open = transform( "打开…" );
        Save = transform( "保存" );
        SaveAs = transform( "另存为…" );
        Rename = transform( "重命名…" );
        SaveSanitizedCopy = transform( "保存脱敏副本…" );
        Info = transform( "会话信息" );
        Clear = transform( "清空会话" );
        DefaultSession = transform( "默认会话" );
        _backTo = transform( "返回 {0}" );
        _returnedTo = transform( "已返回 {0}" );
        _cleared = transform( "已清空会话 {0}；恢复副本 {1} 保留了之前的绘图" );
        _clearRefusedAtRecovery = transform( "{0}；已拒绝清空；继续使用已保存的恢复副本 {1}" );
        _noSavedFile = transform( "会话 {0}：尚无已保存文件" );
        _backupOnly = transform( "会话 {0}：{1}，备份 {2}" );
        _described = transform( "会话 {0}：{1}" );
        _body = transform( "{0} · {1} · {2} · {3} · {4} · {5}{6}{7}" );
        _noRoot = transform( "无主文件" );
        _rootUnreadable = transform( "主文件无法读取（{0}）" );
        _unreadable = transform( "会话 {0}：已保存文件无法读取（{1}），没有可读的备份" );
        _missingImages = transform( " · 缺失 {0} 张图像" );
        _boards = transform( "{0} 个画板" );
        _pageCounts = transform( "{0} 个页面" );
        _shapes = transform( "{0} 个形状" );
        _history = transform( "历史" );
        _noHistory = transform( "无历史" );
        _bytes = transform( "{0} B" );
        _kibibytes = transform( "{0:0.0} KiB" );
        _mebibytes = transform( "{0:0.0} MiB" );
    }

    public override string CloseManageSessionsFirst { get; }

    public override string New { get; }

    public override string Open { get; }

    public override string Save { get; }

    public override string SaveAs { get; }

    public override string Rename { get; }

    public override string SaveSanitizedCopy { get; }
}
