namespace SharpMarker.Configurator;

public sealed partial class SimplifiedChineseBackgroundText : BackgroundText
{
    public override string FilesStatus( string service, string desktop ) => $"服务文件：{service}\n桌面条目：{desktop}";

    public override string ServiceStatus( string files, string enabled, string active ) => $"{files}\n服务启用状态：{enabled}\n服务活动状态：{active}";

    public override string ServiceUnavailable( string files, string error ) => $"{files}\n服务不可用：{error}";

    public override string ActionStatus( string result, string status ) => $"{result}\n{status}";
}
