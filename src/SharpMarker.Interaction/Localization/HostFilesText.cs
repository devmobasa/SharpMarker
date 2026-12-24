using System.Globalization;

namespace SharpMarker.Interaction.Localization;

/// <summary>Dialog titles and results of the file actions in the macOS and Windows hosts.</summary>
public sealed partial class HostFilesText
{
    public required string SaveDrawing { get; init; }

    public required string DrawingSaved { get; init; }

    public required string DrawingOpened { get; init; }

    public required string UntitledDrawing { get; init; }

    public required string UnsavedChangesFormat { get; init; }

    public required string NoUnsavedChangesFormat { get; init; }

    public required string ExportPng { get; init; }

    public required string PngExported { get; init; }

    public required string ExportPdf { get; init; }

    public required string ExportSvg { get; init; }

    public required string ExportBoardSvg { get; init; }

    public required string RecordingNotSaved { get; init; }

    public string UnsavedChanges( string drawing ) =>
        string.Format( CultureInfo.InvariantCulture, UnsavedChangesFormat, drawing );

    public string NoUnsavedChanges( string drawing ) =>
        string.Format( CultureInfo.InvariantCulture, NoUnsavedChangesFormat, drawing );

    public static HostFilesText English { get; } = new( )
    {
        SaveDrawing = "Save drawing",
        DrawingSaved = "Drawing saved. Open it later to restore editable ink and undo history.",
        DrawingOpened = "Drawing opened.",
        UntitledDrawing = "Untitled drawing",
        UnsavedChangesFormat = "{0} • Unsaved changes",
        NoUnsavedChangesFormat = "{0} • Saved / unchanged",
        ExportPng = "Export transparent PNG",
        PngExported = "PNG exported with transparent background. Save drawing separately to keep editing and undo history.",
        ExportPdf = "Export PDF",
        ExportSvg = "Export SVG",
        ExportBoardSvg = "Export board SVG files (numbered by page)",
        RecordingNotSaved = "The recording could not be saved; retained takes can be recovered or discarded."
    };

    public static HostFilesText SimplifiedChinese { get; } = new( )
    {
        SaveDrawing = "保存绘图",
        DrawingSaved = "绘图已保存。以后打开即可恢复可编辑的笔迹和撤销历史。",
        DrawingOpened = "绘图已打开。",
        UntitledDrawing = "未命名的绘图",
        UnsavedChangesFormat = "{0} · 有未保存的更改",
        NoUnsavedChangesFormat = "{0} · 已保存或未更改",
        ExportPng = "导出透明 PNG",
        PngExported = "已导出背景透明的 PNG。请另行保存绘图，以便继续编辑并保留撤销历史。",
        ExportPdf = "导出 PDF",
        ExportSvg = "导出 SVG",
        ExportBoardSvg = "导出画板的 SVG 文件（按页面编号）",
        RecordingNotSaved = "无法保存录制；保留的片段可以恢复或丢弃。"
    };
}
