using SharpMarker.Config;

namespace SharpMarker.Configurator;

public sealed partial class SimplifiedChineseEditorText : EditorText
{
    public override string WindowsShortcutScope => $"画布快捷键需要画布获得焦点。请在 {BuildInfo.ProductName} 控制面板中设置 Windows 全局快捷键。";
}
