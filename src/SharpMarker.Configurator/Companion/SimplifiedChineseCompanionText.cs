namespace SharpMarker.Configurator;

public sealed class SimplifiedChineseCompanionText : CompanionText
{
    public override string AboutTitle => "关于 Wayscriber";

    public override string WaylandTagline => "Wayland 屏幕标注";

    public override string WindowsTagline => "Windows 屏幕标注";

    public override string MacTagline => "macOS 屏幕标注";

    public override string OpenSession => "打开 Wayscriber 会话";

    public override string ChooseImage => "选择图像";

    public override string SessionPickerTitle => "Wayscriber 会话选择器";

    public override string ImagePickerTitle => "Wayscriber PNG 选择器";

    public override string SessionFilter => "Wayscriber 会话";

    public override string ImageFilter => "PNG 和 JPEG 图像";

    public override string ChooseOneFile => "请选择一个本地文件";

    public override string NonLocalFile => "所选文件不是本地文件";
}
