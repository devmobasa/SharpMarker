namespace SharpMarker.Services.Images;

public sealed class SimplifiedChineseFileChooserText : FileChooserText
{
    public override string ChooseImage => "选择图像";

    public override string OpenSession => "打开 Wayscriber 会话";

    public override string ImageFilter => "PNG 和 JPEG 图像";

    public override string SessionFilter => "Wayscriber 会话";

    public override string ChoosePdf => "选择 PDF";

    public override string PdfFilter => "PDF 文档";
}
