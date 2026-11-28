namespace SharpMarker.Configurator;

public sealed partial class EnglishEditorText
{
    public override string WindowsCaptureDescription => _changesTransform( "Configure screenshots, drawing exports and screen text recognition." );

    public override string WindowsCaptureEnabledHelp =>
        _changesTransform( "Enable screenshots, screen text recognition, and PNG, PDF and SVG drawing exports." );

    public override string WindowsCaptureDirectoryHelp =>
        _changesTransform( "Save screenshots and canvas PNGs to this folder. The tray’s Export PNG dialog also starts here." );

    public override string WindowsCaptureFilenameHelp =>
        _changesTransform( "Name screenshots and canvas PNGs, and suggest a name in the tray’s Export PNG dialog." );

    public override string WindowsPdfFilenameHelp => _changesTransform( "Suggest a filename when exporting the drawing document as PDF or SVG." );

    public override string WindowsCaptureClipboardHelp =>
        _changesTransform( "Also copy the image when saving a screenshot or a canvas PNG with the default command." );
}
