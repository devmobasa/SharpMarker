using SharpMarker.Interaction.Operations;

namespace SharpMarker.Interaction.Tests;

public sealed class SvgPagesKeptTextTests
{
    /// <summary>A numbered SVG export that stopped part way says why, and names the pages it saved and the folder they stay in.</summary>
    [Fact]
    public void AStoppedSvgExportNamesWhyItStoppedAndThePagesThatStayInTheirFolder( )
    {
        var folder = Path.Combine( Path.GetTempPath( ), "Exports" );
        var notice = new SvgPagesKeptNotice( [Path.Combine( folder, "Board-1.svg" ), Path.Combine( folder, "Board-2.svg" )],
            new DiagnosticWorkerNotice( "The disk is full" ) );

        Assert.Equal( $"SVG export stopped: The disk is full. The pages already saved stay in {folder}: Board-1.svg, Board-2.svg",
            notice.Format( UiText.English ) );
        Assert.Equal( $"SVG 导出已停止：操作已取消。已保存的页面保留在 {folder}：Board-1.svg, Board-2.svg",
            (notice with { Reason = WorkerNoticeId.OperationCanceled }).Format( UiText.SimplifiedChinese ) );
    }
}
