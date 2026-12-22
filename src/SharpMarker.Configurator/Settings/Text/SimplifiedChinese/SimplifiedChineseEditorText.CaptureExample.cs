namespace SharpMarker.Configurator;

public sealed partial class SimplifiedChineseEditorText : EditorText
{
    public override string EmptyFilenameTemplate => "输入文件名模板以查看示例。";

    public override string ExampleBoard => "白板";

    public override string ExamplePage => "第2页";

    public override string SavesAs( string path ) => $"保存为 {path}";

    public override string UnknownPlaceholder( string token ) => $"未知文件名参数：{token}";

    public override string DescriptionWithRange( string description, string range ) => $"{description}范围为 {range}。";

    public override string DescriptionWithMinimum( string description, string minimum ) => $"{description}最小为 {minimum}。";

    public override string EmptyTextProblem( string fallback ) => $"此项不能为空。将改用 {fallback}。";

    public override string OcrLanguagesProblem( string fallback ) => $"请用 + 连接语言代码，例如 eng+deu。在其有效之前将使用 {fallback}。";

    public override string LabelTemplateProblem => "只能使用上方的占位符，用 {{ 或 }} 表示花括号，且最多 1024 个字符。在标签有效之前将使用默认标签。";

    public override string NumberProblem => "请输入数字，例如 14 或 14.5。将继续使用上一个有效数字。";
}
