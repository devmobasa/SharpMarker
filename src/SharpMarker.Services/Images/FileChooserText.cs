namespace SharpMarker.Services.Images;

/// <summary>Titles and filter captions captured when an image or session chooser opens.</summary>
public abstract class FileChooserText
{
    public abstract string ChooseImage { get; }

    public abstract string OpenSession { get; }

    public abstract string ImageFilter { get; }

    public abstract string SessionFilter { get; }

    public abstract string ChoosePdf { get; }

    public abstract string PdfFilter { get; }
}

public sealed class EnglishFileChooserText : FileChooserText
{
    public EnglishFileChooserText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        ChooseImage = transform( "Choose image" );
        OpenSession = transform( "Open Wayscriber session" );
        ImageFilter = transform( "PNG and JPEG images" );
        SessionFilter = transform( "Wayscriber sessions" );
        ChoosePdf = transform( "Choose PDF" );
        PdfFilter = transform( "PDF documents" );
    }

    public override string ChooseImage { get; }

    public override string OpenSession { get; }

    public override string ImageFilter { get; }

    public override string SessionFilter { get; }

    public override string ChoosePdf { get; }

    public override string PdfFilter { get; }
}
