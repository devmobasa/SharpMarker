namespace SharpMarker.Interaction.Localization;

/// <summary>Dialog titles and results of the file actions in the macOS and Windows hosts.</summary>
public abstract class HostFilesText
{
    public abstract string SaveDrawing { get; }

    public abstract string DrawingSaved { get; }

    public abstract string DrawingOpened { get; }

    public abstract string UntitledDrawing { get; }

    public abstract string UnsavedChanges( string drawing );

    public abstract string NoUnsavedChanges( string drawing );

    public abstract string ExportPng { get; }

    public abstract string PngExported { get; }

    public abstract string ExportPdf { get; }

    public abstract string ExportSvg { get; }

    public abstract string ExportBoardSvg { get; }

    public abstract string RecordingNotSaved { get; }
}
