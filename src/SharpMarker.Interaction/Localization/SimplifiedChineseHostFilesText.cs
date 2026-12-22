using System.Globalization;

namespace SharpMarker.Interaction.Localization;

public sealed class SimplifiedChineseHostFilesText : HostFilesText
{
    private readonly string _unsavedChanges;

    private readonly string _noUnsavedChanges;

    public SimplifiedChineseHostFilesText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        SaveDrawing = transform( "保存绘图" );
        DrawingSaved = transform( "绘图已保存。以后打开即可恢复可编辑的笔迹和撤销历史。" );
        DrawingOpened = transform( "绘图已打开。" );
        UntitledDrawing = transform( "未命名的绘图" );
        _unsavedChanges = transform( "{0} · 有未保存的更改" );
        _noUnsavedChanges = transform( "{0} · 已保存或未更改" );
        ExportPng = transform( "导出透明 PNG" );
        PngExported = transform( "已导出背景透明的 PNG。请另行保存绘图，以便继续编辑并保留撤销历史。" );
        ExportPdf = transform( "导出 PDF" );
        ExportSvg = transform( "导出 SVG" );
        ExportBoardSvg = transform( "导出画板的 SVG 文件（按页面编号）" );
        RecordingNotSaved = transform( "无法保存录制；保留的片段可以恢复或丢弃。" );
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
