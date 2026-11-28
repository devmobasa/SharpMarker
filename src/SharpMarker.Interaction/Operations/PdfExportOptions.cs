using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Domain;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Interaction.Operations;

/// <summary>Validated PDF presentation choices; the renderer consumes geometry and text without depending on configuration types.</summary>
public sealed class PdfExportOptions
{
    public static readonly PdfExportOptions Default = new( new PdfConfig( ) );

    private readonly PdfConfig _config;

    private PdfExportOptions( PdfConfig config ) => _config = config.Normalize( );

    public static PdfExportOptions From( PdfConfig config ) => new( config );

    public bool ActualSize => _config.Fit == PdfFit.Viewport;

    public bool FitContent => _config.Fit == PdfFit.FitContentToPage;

    public float PageMargin => _config.PageMargin;

    public float ContentSourcePadding => _config.ContentSourcePadding;

    public bool Labels => _config.Labels;

    public float LabelMargin => _config.LabelMargin;

    public float LabelFontSize => _config.LabelFontSize;

    public Size2? PaperSize => _config.PageSize switch
    {
        PdfPageSize.A4 => new( 595.276f, 841.89f ),
        PdfPageSize.Letter => new( 612, 792 ),
        PdfPageSize.Custom => new( _config.CustomWidth, _config.CustomHeight ),
        _ => null
    };

    public Size2 Orient( Size2 paper, Size2 source )
    {
        var landscape = _config.Orientation switch
        {
            PdfOrientation.Portrait => false,
            PdfOrientation.Landscape => true,
            _ => _config.PageSize == PdfPageSize.Screen ? paper.Width >= paper.Height : source.Width >= source.Height
        };

        return landscape == (paper.Width >= paper.Height) ? paper : new( paper.Height, paper.Width );
    }

    /// <summary>The label's alignment inside the paper margin: 0 at the start, 1 at the end, .5 at the centre.</summary>
    public Point2 LabelAnchor => _config.LabelPosition switch
    {
        PdfLabelPosition.TopLeft => new( 0, 0 ),
        PdfLabelPosition.TopRight => new( 1, 0 ),
        PdfLabelPosition.BottomLeft => new( 0, 1 ),
        PdfLabelPosition.BottomRight => new( 1, 1 ),
        _ => new( .5f, 1 )
    };

    /// <summary>
    /// The label of the page at <paramref name="index"/> of <paramref name="count"/>: the exporter's values where it gave them, otherwise
    /// the page's own name and place in the document.
    /// </summary>
    public string Label( IReadOnlyDictionary<string, string>? given, string pageName, int index, int count )
    {
        var template = _config.LabelContent switch
        {
            PdfLabelContent.BoardAndPage => PdfLabelTemplate.Default,
            PdfLabelContent.DocumentPage => "{document_page}/{document_pages}",
            PdfLabelContent.BoardName => "{board_name}",
            PdfLabelContent.PageName => "{page_name}",
            _ => _config.LabelTemplate
        };

        return PdfLabelTemplate.Expand( template, key => given?.GetValueOrDefault( key ) ?? PageValue( key, pageName, index, count ) ) ?? "";
    }

    private static string PageValue( string key, string pageName, int index, int count ) => key switch
    {
        ConfigTokens.ProtocolNames.PageName => pageName,
        ConfigTokens.ProtocolNames.DocumentPage => (index + 1).ToString( CultureInfo.InvariantCulture ),
        ConfigTokens.ProtocolNames.DocumentPages => count.ToString( CultureInfo.InvariantCulture ),
        _ => ""
    };
}
