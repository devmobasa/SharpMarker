using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Presentation;

namespace SharpMarker.Interaction.Runtime.Host;

internal static class UiLabels
{
    internal static string ToolName( Tool tool, LabelText text, EraserMode eraser = EraserMode.Object ) =>
        tool == Tool.Eraser ? text.Erasers[eraser] : text.Tools[tool];

    internal static string PresentationName( PresentationMode mode, LabelText text ) => text.Presentations[mode];

    internal static string PolygonCommand( PolygonGeneratorKind kind ) => kind switch
    {
        PolygonGeneratorKind.Triangle => CommandNames.EnterTriangleMode,
        PolygonGeneratorKind.Parallelogram => CommandNames.EnterParallelogramMode,
        PolygonGeneratorKind.Rhombus => CommandNames.EnterRhombusMode,
        PolygonGeneratorKind.Freeform => CommandNames.EnterFreeformPolygonMode,
        _ => CommandNames.EnterPolygonMode
    };

    internal static string BackgroundName( Backdrop backdrop, LabelText text ) => backdrop switch
    {
        { Picture: not null } => text.Image,
        { Board: { } color } when color == BoardColors.Whiteboard => text.Whiteboard,
        { Board: { } color } when color == BoardColors.Blackboard => text.Blackboard,
        { Board: { } color } => text.Solid( color.ToHex( ) ),
        _ => text.Transparent
    };

    /// <summary>The page's board by name, or, for a page that keeps a colour or the desktop from before boards, what it shows.</summary>
    /// <summary>A paper's name, as the board editor's tiles and their tooltips give it.</summary>
    internal static string PaperName( PaperKind kind, LabelText text ) => text.Papers[kind];

    internal static string BoardName( Document document, Scene page, LabelText text ) => page.Background is InheritBackground or ImageBackground
        ? document.BoardOf( page )
            .Name
        : BackgroundName( document.BackdropOf( page ), text );

    /// <summary>Where a page stands among its board's pages, as "2 of 5".</summary>
    internal static string PagePosition( Document document, Scene page, LabelText text )
    {
        var (index, count) = document.PagePlace( page );

        return text.PagePosition( index + 1, count );
    }
}
