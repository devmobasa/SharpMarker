using System.Collections.Immutable;
using System.Text;

namespace SharpMarker.Config;

public enum PdfPageSize
{
    Screen, A4, Letter, Custom
}

public enum PdfOrientation
{
    Auto, Portrait, Landscape
}

public enum PdfFit
{
    Viewport, FitViewportToPage, FitContentToPage
}

public enum PdfLabelPosition
{
    TopLeft, TopRight, BottomLeft, BottomRight, BottomCenter
}

public enum PdfLabelContent
{
    CustomTemplate, BoardAndPage, DocumentPage, BoardName, PageName
}

/// <summary>PDF defaults shared by the three save commands; distances are PDF points except content padding, in scene units.</summary>
public sealed record PdfConfig
{
    public PdfPageSize PageSize { get; init; } = PdfPageSize.Screen;

    public PdfOrientation Orientation { get; init; } = PdfOrientation.Auto;

    public PdfFit Fit { get; init; } = PdfFit.Viewport;

    public float CustomWidth { get; init; } = PdfPageLimits.DefaultCustomWidth;

    public float CustomHeight { get; init; } = PdfPageLimits.DefaultCustomHeight;

    public float PageMargin { get; init; }

    public float ContentSourcePadding { get; init; } = PdfPageLimits.DefaultContentPadding;

    public bool Labels { get; init; }

    public PdfLabelPosition LabelPosition { get; init; } = PdfLabelPosition.BottomCenter;

    public PdfLabelContent LabelContent { get; init; } = PdfLabelContent.CustomTemplate;

    public string LabelTemplate { get; init; } = PdfLabelTemplate.Default;

    /// <summary>How finely Import PDF renders a page.</summary>
    public int ImportDpi { get; init; } = PdfImportLimits.DefaultDpi;

    public float LabelFontSize { get; init; } = PdfPageLimits.DefaultLabelFontSize;

    public float LabelMargin { get; init; } = PdfPageLimits.DefaultLabelMargin;

    public PdfConfig Normalize( ) => this with
    {
        ImportDpi = Math.Clamp( ImportDpi, PdfImportLimits.MinimumDpi, PdfImportLimits.MaximumDpi ),
        PageSize = Enum.IsDefined( PageSize ) ? PageSize : PdfPageSize.Screen,
        Orientation = Enum.IsDefined( Orientation ) ? Orientation : PdfOrientation.Auto,
        Fit = Enum.IsDefined( Fit ) ? Fit : PdfFit.Viewport,
        CustomWidth = Number( CustomWidth, PdfPageLimits.DefaultCustomWidth, PdfPageLimits.MinimumCustomSize, PdfPageLimits.MaximumCustomSize ),
        CustomHeight = Number( CustomHeight, PdfPageLimits.DefaultCustomHeight, PdfPageLimits.MinimumCustomSize, PdfPageLimits.MaximumCustomSize ),
        PageMargin = Number( PageMargin, 0, 0, PdfPageLimits.MaximumMargin ),
        ContentSourcePadding = Number( ContentSourcePadding, PdfPageLimits.DefaultContentPadding, 0, PdfPageLimits.MaximumContentPadding ),
        LabelPosition = Enum.IsDefined( LabelPosition ) ? LabelPosition : PdfLabelPosition.BottomCenter,
        LabelContent = Enum.IsDefined( LabelContent ) ? LabelContent : PdfLabelContent.CustomTemplate,
        LabelTemplate = PdfLabelTemplate.Valid( LabelTemplate ) ? LabelTemplate : PdfLabelTemplate.Default,
        LabelFontSize = Number( LabelFontSize, PdfPageLimits.DefaultLabelFontSize, PdfPageLimits.MinimumLabelFontSize, PdfPageLimits.MaximumLabelFontSize ),
        LabelMargin = Number( LabelMargin, PdfPageLimits.DefaultLabelMargin, 0, PdfPageLimits.MaximumMargin )
    };

    private static float Number( float value, float fallback, float min, float max ) =>
        float.IsFinite( value ) ? Math.Clamp( value, min, max ) : fallback;
}

/// <summary>Wayscriber's label placeholders and escaped braces, with bounded, single-line output.</summary>
public static class PdfLabelTemplate
{
    public const string Default = "{board_name} - {page_name} ({document_page}/{document_pages})";

    private static readonly ImmutableArray<string> Names =
    [
        ProtocolNames.BoardName,
        ProtocolNames.PageName,
        ProtocolNames.DocumentPage,
        ProtocolNames.DocumentPages,
        "page",
        "pages",
        ProtocolNames.AppBoard,
        ProtocolNames.AppBoards,
        ProtocolNames.ExportBoard,
        ProtocolNames.ExportBoards
    ];

    /// <summary>Every placeholder a label can hold, in its braces, the ones the default label uses first.</summary>
    public static ImmutableArray<string> Placeholders { get; } = [.. Names.Select( name => "{" + name + "}" )];

    public static bool Valid( string? template ) => template is { Length: > 0 and <= 1024 } && Expand( template, _ => "" ) is not null;

    public static string? Expand( string template, Func<string, string> value )
    {
        var result = new StringBuilder( );
        for ( var index = 0; index < template.Length; index++ )
        {
            var ch = template[index];
            if ( ch is not ('{' or '}') )
            {
                result.Append( ch );

                continue;
            }

            if ( index + 1 < template.Length && template[index + 1] == ch )
            {
                result.Append( ch );
                index++;

                continue;
            }

            var end = template.IndexOf( '}', index + 1 );
            if ( ch == '}' || end < 0 || !Names.Contains( template[(index + 1)..end] ) )
            {
                return null;
            }

            result.Append( value( template[(index + 1)..end] ) );
            index = end;
        }

        for ( var index = 0; index < result.Length; index++ )
        {
            var ch = result[index];
            if ( char.IsControl( ch ) || ch is '\u2028' or '\u2029' )
            {
                result[index] = ' ';
            }
        }

        return result.ToString( );
    }
}

/// <summary>The page, margin and label sizes of PDF export, in points, which configuration keeps to and Settings offers.</summary>
public static class PdfPageLimits
{
    public const float DefaultCustomWidth = 800;

    public const float DefaultCustomHeight = 600;

    public const float MinimumCustomSize = 1;

    public const float MaximumCustomSize = 14_400;

    /// <summary>The widest margin, inside the paper edges or between labels and the edges.</summary>
    public const float MaximumMargin = 240;

    public const float DefaultContentPadding = 24;

    public const float MaximumContentPadding = 1000;

    public const float DefaultLabelFontSize = 10;

    public const float MinimumLabelFontSize = 1;

    public const float MaximumLabelFontSize = 72;

    public const float DefaultLabelMargin = 12;
}

public static class PdfImportLimits
{
    public const int DefaultDpi = 150;

    public const int MinimumDpi = 72;

    public const int MaximumDpi = 300;
}
