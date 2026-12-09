namespace SharpMarker.Configurator;

public sealed partial class SimplifiedChineseBackgroundText : BackgroundText
{
    public override string Title => "后台";

    public override string InitialStatus => "选择刷新以读取服务和桌面条目状态。";

    public override string Refresh => "刷新";

    public override string InstallService => "安装、启用并启动服务";

    public override string InstallServiceOnly => "仅安装服务";

    public override string RemoveService => "移除服务并恢复先前的设置";

    public override string InstallDesktop => "安装桌面条目";

    public override string RemoveDesktop => "移除桌面条目并恢复先前的文件";

    public override string OpenShortcuts => "设置显示或隐藏快捷键";

    public override string Working => "正在处理…";
}
