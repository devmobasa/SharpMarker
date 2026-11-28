namespace SharpMarker.Configurator;

public sealed partial class SimplifiedChineseEditorText
{
    public override string WindowsCaptureDescription => "配置屏幕截图、绘图导出和屏幕文字识别。";

    public override string WindowsCaptureEnabledHelp => "启用屏幕截图、屏幕文字识别及 PNG、PDF 和 SVG 绘图导出。";

    public override string WindowsCaptureDirectoryHelp => "将屏幕截图和画布 PNG 保存到此文件夹。托盘的“导出 PNG”对话框也会从此处打开。";

    public override string WindowsCaptureFilenameHelp => "为屏幕截图和画布 PNG 命名，并在托盘的“导出 PNG”对话框中建议文件名。";

    public override string WindowsPdfFilenameHelp => "导出绘图文档为 PDF 或 SVG 时建议文件名。";

    public override string WindowsCaptureClipboardHelp => "使用默认命令保存屏幕截图或画布 PNG 时，也将图像复制到剪贴板。";
}
