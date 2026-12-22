using System.Globalization;

namespace SharpMarker.Interaction.Localization;

public sealed class EnglishHostFilesText : HostFilesText
{
    private readonly string _unsavedChanges;

    private readonly string _noUnsavedChanges;

    public EnglishHostFilesText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        SaveDrawing = transform( "Save drawing" );
        DrawingSaved = transform( "Drawing saved. Open it later to restore editable ink and undo history." );
        DrawingOpened = transform( "Drawing opened." );
        UntitledDrawing = transform( "Untitled drawing" );
        _unsavedChanges = transform( "{0} • Unsaved changes" );
        _noUnsavedChanges = transform( "{0} • Saved / unchanged" );
        ExportPng = transform( "Export transparent PNG" );
        PngExported = transform( "PNG exported with transparent background. Save drawing separately to keep editing and undo history." );
        ExportPdf = transform( "Export PDF" );
        ExportSvg = transform( "Export SVG" );
        ExportBoardSvg = transform( "Export board SVG files (numbered by page)" );
        RecordingNotSaved = transform( "The recording could not be saved; retained takes can be recovered or discarded." );
    }

    public override string SaveDrawing { get; }

    public override string DrawingSaved { get; }

    public override string DrawingOpened { get; }

    public override string UntitledDrawing { get; }

    public override string UnsavedChanges( string drawing ) => string.Format( CultureInfo.InvariantCulture, _unsavedChanges, drawing );

    public override string NoUnsavedChanges( string drawing ) => string.Format( CultureInfo.InvariantCulture, _noUnsavedChanges, drawing );

    public override string ExportPng { get; }

    public override string PngExported { get; }

    public override string ExportPdf { get; }

    public override string ExportSvg { get; }

    public override string ExportBoardSvg { get; }

    public override string RecordingNotSaved { get; }
}
