using System.Globalization;

namespace SharpMarker.Interaction.Localization;

public sealed class SimplifiedChineseFeedbackText : FeedbackText
{
    private readonly string _recoveries;

    public SimplifiedChineseFeedbackText( Func<string, string>? transform = null ) : base( new Dictionary<ResultTextKey, string>
    {
        [ResultTextKey.ShowAgain] = "重新显示",
        [ResultTextKey.SetupCheck] = "检查安装",
        [ResultTextKey.OpenRecovery] = "打开恢复副本",
        [ResultTextKey.GoLive] = "恢复实时画面",
        [ResultTextKey.RecentRestored] = "已恢复到最近会话"
    }, transform )
    {
        transform ??= static value => value;
        CopyPath = transform( "复制路径" );
        OpenFolder = transform( "打开文件夹" );
        Undo = transform( "撤销" );
        Restore = transform( "恢复" );
        Exit = transform( "退出" );
        Clear = transform( "清空" );
        LiveDesktop = transform( "实时桌面" );
        Settings = transform( "设置" );
        Shortcuts = transform( "快捷键" );
        Edit = transform( "编辑" );
        PathCopied = transform( "路径已复制" );
        Cancel = transform( "取消" );
        ClosePanel = transform( "请先关闭已打开的面板" );
        EnterNumber = transform( "请输入数字" );
        ItemUnavailable = transform( "此项目不可用" );
        WrapWidth = transform( "换行宽度 · 双击清除" );
        _recoveries = transform( "找到 {0} 份恢复副本 · 全部关闭" );
    }

    public override string CopyPath { get; }

    public override string OpenFolder { get; }

    public override string Undo { get; }

    public override string Restore { get; }

    public override string Exit { get; }

    public override string Clear { get; }

    public override string LiveDesktop { get; }

    public override string Settings { get; }

    public override string Shortcuts { get; }

    public override string Edit { get; }

    public override string PathCopied { get; }

    public override string Cancel { get; }

    public override string ClosePanel { get; }

    public override string EnterNumber { get; }

    public override string ItemUnavailable { get; }

    public override string WrapWidth { get; }

    public override string Recoveries( int count ) => string.Format( CultureInfo.InvariantCulture, _recoveries, count );
}
