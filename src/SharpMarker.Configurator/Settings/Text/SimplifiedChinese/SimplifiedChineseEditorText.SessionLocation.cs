using SharpMarker.Config;

namespace SharpMarker.Configurator;

public sealed partial class SimplifiedChineseEditorText
{
    public override string WindowsSessionLocationHelp =>
        $"请选择本地 NTFS 驱动器上的默认绘图文件。留空则使用配置目录中的默认文件。重启 {BuildInfo.ProductName} 后生效。";

    public override string WindowsSessionLocationUnavailable => "请选择本地现有文件夹中的完整 .wayscriber 文件路径。";

    public override string WindowsSessionLocation( string path ) => $"重启后的默认绘图 · {path}";
}
