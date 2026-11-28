namespace SharpMarker.Configurator;

public sealed partial class SimplifiedChineseEditorText : EditorText
{
    public override string EmptyFilenameTemplate => "输入文件名模板以查看示例。";

    public override string ExampleBoard => "白板";

    public override string ExamplePage => "第2页";

    public override string SavesAs( string path ) => $"保存为 {path}";

    public override string UnknownPlaceholder( string token ) => $"未知文件名参数：{token}";
}
