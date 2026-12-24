using System.Globalization;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Localization;

public sealed class EnglishActivityText : ActivityText
{
    private readonly Func<string, string> _text;

    public EnglishActivityText( Func<string, string>? transform = null ) : base( transform, NameCaptions, StateCaptions, PdfCaptions ) =>
        _text = transform ?? (static value => value);

    public override string Title => _text( "Activity" );

    public override string Empty => _text( "Nothing has run yet" );

    public override string Now => _text( "now" );

    public override string NeedsVisibleChrome => _text( "Leave Presenter, Focus or passthrough mode to see activity" );

    public override string Retry => _text( "Retry" );

    public override string Minutes( int minutes ) => string.Format( CultureInfo.InvariantCulture, _text( "{0} min" ), minutes );

    public override string Progress( int done, int total ) => string.Format( CultureInfo.InvariantCulture, _text( "page {0}/{1}" ), done, total );

    public override string Segment( int running, int unread ) =>
        string.Format( CultureInfo.InvariantCulture, _text( "Activity {0}{1}" ), running > 0 ? running : unread, unread > 0 ? " ●" : "" );

    public override string Svg( bool wholeBoard ) => _text( wholeBoard ? "SVG · current board" : "SVG · current page" );

    public override string Screenshot( string area ) => area switch
    {
        "region" => _text( "Screenshot · region" ),
        "window" => _text( "Screenshot · window" ),
        _ => _text( "Screenshot · full screen" )
    };

    private static readonly Dictionary<OperationSlot, string> NameCaptions = new( )
    {
        [OperationSlot.Capture] = "Screenshot",
        [OperationSlot.Export] = "Image export",
        [OperationSlot.Review] = "Image review",
        [OperationSlot.ReviewDelivery] = "Save reviewed image",
        [OperationSlot.ReviewCut] = "Prepare image cuts",
        [OperationSlot.Import] = "Image import",
        [OperationSlot.ShapeClipboard] = "Drawing clipboard",
        [OperationSlot.BackgroundDecode] = "Page image",
        [OperationSlot.ObjectDecode] = "Object image",
        [OperationSlot.ZoomFreeze] = "Freeze screen",
        [OperationSlot.RedactionFreeze] = "Prepare redaction",
        [OperationSlot.ColorSample] = "Pick colour",
        [OperationSlot.ColorCopy] = "Copy colour",
        [OperationSlot.ColorPaste] = "Paste colour",
        [OperationSlot.TextCopy] = "Copy text",
        [OperationSlot.TextPaste] = "Paste text",
        [OperationSlot.SessionFile] = "Session file",
        [OperationSlot.Configurator] = "Settings",
        [OperationSlot.About] = "About",
        [OperationSlot.TextRecognition] = "Copy text from screen",
        [OperationSlot.CaptureFolder] = "Open capture folder",
        [OperationSlot.UpdateCheck] = "Check for updates",
        [OperationSlot.ReplayExport] = "Save replay",
        [OperationSlot.PdfImport] = "PDF import",
        [OperationSlot.RecordingStart] = "Start recording",
        [OperationSlot.RecordingFinish] = "Save recording",
        [OperationSlot.TrayLink] = "Open link"
    };

    private static readonly Dictionary<ActivityState, string> StateCaptions = new( )
    {
        [ActivityState.Running] = "Running",
        [ActivityState.Done] = "Done",
        [ActivityState.Failed] = "Failed",
        [ActivityState.Cancelled] = "Cancelled"
    };

    private static readonly Dictionary<PdfScope, string> PdfCaptions = new( )
    {
        [PdfScope.All] = "PDF · all boards",
        [PdfScope.Board] = "PDF · current board",
        [PdfScope.Page] = "PDF · current page"
    };
}
