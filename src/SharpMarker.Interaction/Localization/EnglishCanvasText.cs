namespace SharpMarker.Interaction.Localization;

public sealed partial class EnglishCanvasText : CanvasText
{
    public EnglishCanvasText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        Circle = transform( "Circle" );
        Ellipse = transform( "Ellipse" );
        Line = transform( "Line" );
        Rectangle = transform( "Rectangle" );
        Triangle = transform( "Triangle" );
        _recognizedWithKey = transform( "{0} · {1} keeps ink" );
        _recognizedUndo = transform( "{0} · Undo keeps ink" );
        CropHint = transform( "Crop · Enter applies · Escape cancels" );
        InvalidPolygon = transform( "A polygon needs three distinct points that are not on one line." );
        DesktopCaptureDisabledUseSecure = transform( "Desktop capture is disabled; use Secure, Black out or a board background" );
        FinishCroppingWithEnterOrCancelWithEscape = transform( "Finish cropping with Enter or cancel with Escape" );
        EditNotCommittedPageUnchanged = transform( "The edit could not be committed; the saved page is unchanged." );
        Callout = transform( "Callout" );
        WindowTooSmallForTheMenu = transform( "Window too small for the menu" );
        ContextMenuOff = transform( "The context menu is off in Settings" );
        PolygonHint = transform( "Click points · Enter or double-click finishes · Backspace removes · Esc cancels" );
    }


    public override string DesktopCaptureDisabledUseSecure { get; }

    public override string FinishCroppingWithEnterOrCancelWithEscape { get; }

    public override string EditNotCommittedPageUnchanged { get; }

    public override string Callout { get; }

    public override string WindowTooSmallForTheMenu { get; }

    public override string ContextMenuOff { get; }

    public override string PolygonHint { get; }
}
