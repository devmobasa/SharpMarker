using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Interaction.Sessions;

/// <summary>
/// What the configuration gives a new session and Reset tool defaults: the boards, the board it opens on and the tools. A pure mapping from
/// configuration to drawing values, which the overlay, the command line, saved sessions and the Settings previews share.
/// </summary>
public static class SessionDefaults
{
    /// <summary>
    /// A new session: the built-in boards as the templates set them, on the board boards.start names or else the default mode's. When it names
    /// a template, the board is made from it and opened, or the session stays on the default mode's board if it cannot be made. The pen takes
    /// the colour the board it opens on asks for, as arriving on that board gives it.
    /// </summary>
    internal static Session NewSession( string name, TimeProvider time, AppConfig config )
    {
        var session = Session.Create( name, time, StartBoard( config ), ConfiguredBoards.BuiltIns( config.Boards ) ) with
        {
            Tools = DefaultTools( config )
        };

        if ( ConfiguredBoards.Made( config.Boards, config.Boards.Start ) is { } template )
        {
            var made = SceneCommands.Opened(
                BoardEdits.Create( session, template with { Name = BoardEdits.NewName( session.Document, template.Name ) }, config.Boards.MaxCount ),
                session.Document );

            session = made.Success ? made.Value : session;
        }

        var board = session.Document.ActiveBoard;

        return board.Pen.For( board.Look ) is { } color
            ? session with { Tools = ToolDefaults.WithBoardPen( session.Tools, color ) }
            : session;
    }

    /// <summary>
    /// What <see cref="AppState.PenBeforeBoards"/> starts as for a new session: the configured default colour, its pen's before the board, when
    /// the board it opens on gives the pen a colour of its own, else none.
    /// </summary>
    internal static Rgba? FirstPenBeforeBoards( Session session, AppConfig config ) =>
        session.Document.ActiveBoard is var board && board.Pen.For( board.Look ) is not null ? DrawingColors.Named( config.Drawing.DefaultColor ) : null;

    /// <summary>The built-in board a new session starts on: the one boards.start names when it is one, else the one the default mode names.</summary>
    internal static BoardId StartBoard( AppConfig config ) =>
        config.Boards.Start is { } start && BoardTemplates.BuiltIns.Any( board => board.Id.Value == start )
            ? new( start )
            : config.Overlay.DefaultMode switch
            {
                OverlayMode.Whiteboard => BoardId.Whiteboard,
                OverlayMode.Blackboard => BoardId.Blackboard,
                _ => BoardId.Overlay
            };

    /// <summary>The eraser a new session or Reset tool defaults starts with, as <c>drawing.eraserMode</c> chooses.</summary>
    internal static EraserMode StartingEraserMode( AppConfig config ) =>
        config.Drawing.EraserMode == DefaultEraserMode.Pixel ? EraserMode.Pixel : EraserMode.Object;

    /// <summary>The pixel eraser's brush a new session or Reset tool defaults starts with, as <c>drawing.eraserShape</c> chooses.</summary>
    internal static EraserShape StartingEraserShape( AppConfig config ) =>
        config.Drawing.EraserShape == DefaultEraserShape.Rectangle ? EraserShape.Rectangle : EraserShape.Round;

    /// <summary>The CLI and in-app reset share this value change; document, history and assets are preserved.</summary>
    public static Session ClearToolState( Session session, AppConfig config ) => session with { Tools = DefaultTools( config ), RecentColors = [] };

    internal static ToolSettings ReloadDrawingTools( ToolSettings tools, DrawingConfig previous, DrawingConfig drawing )
    {
        var styles = tools.Styles;
        if ( previous.MinThickness != drawing.MinThickness || previous.MaxThickness != drawing.MaxThickness )
        {
            styles = styles.ToImmutableDictionary( static pair => pair.Key,
                pair => pair.Value with { Width = Math.Clamp( pair.Value.Width, drawing.MinThickness, drawing.MaxThickness ) } );
        }

        var highlighter = styles[Tool.Highlighter];
        if ( highlighter.Opacity == previous.HighlighterOpacity )
        {
            // Still the configured opacity, so it follows the new one; an opacity the user chose stays.
            styles = styles.SetItem( Tool.Highlighter, highlighter with { Opacity = drawing.HighlighterOpacity } );
        }

        var text = tools.Text with
        {
            Family = drawing.FontFamily == previous.FontFamily ? tools.Text.Family : drawing.FontFamily,
            Size = drawing.FontSize == previous.FontSize ? tools.Text.Size : drawing.FontSize
        };

        var smoothing = drawing.SmoothingPasses == previous.SmoothingPasses ? tools.SmoothingPasses : drawing.SmoothingPasses;
        var reloaded = tools.WithDrawingSettings( styles, text, drawing.MinThickness, drawing.MaxThickness, smoothing );

        return reloaded with { StampSize = drawing.StampSize == previous.StampSize ? tools.StampSize : drawing.StampSize };
    }

    public static ToolSettings DefaultTools( AppConfig config )
    {
        // New text has a halo that contrasts with its colour by default, so it reads over busy windows in transparent mode.
        var drawing = config.Drawing;
        var color = DrawingColors.Named( drawing.DefaultColor );
        var text = new TextStyle( drawing.FontFamily, drawing.FontSize, drawing.FontWeight, drawing.FontItalic, Halo: drawing.TextHalo,
            Background: drawing.TextBackground ? TextBackdrop( color ) : null );

        var tools = ToolSettings.Create( drawing.DefaultThickness, drawing.MinThickness, drawing.MaxThickness, text, drawing.HighlighterOpacity );
        tools = tools with
        {
            SmoothingPasses = drawing.SmoothingPasses,
            Arrow = ConfiguredArrow( drawing ),
            Polygon = tools.Polygon with { Sides = drawing.PolygonSides },
            StampSize = drawing.StampSize,
            Redaction = tools.Redaction with { Mode = ConfiguredRedaction( drawing.RedactionStyle ) }
        };

        foreach ( var tool in Enum
                     .GetValues<Tool>( )
                     .Where( tool => tool != Tool.Highlighter ) )
        {
            var style = tools.StyleFor( tool );
            tools = tools.WithStyle( tool, style with
            {
                Stroke = color,
                Fill = tool == Tool.Callout || drawing.FillShapes && FilledByDefault( tool ) ? color : style.Fill,
                Width = tool == Tool.Eraser && drawing.EraserSize > 0 ? drawing.EraserSize : style.Width
            } );
        }

        return tools;
    }

    /// <summary>
    /// The tools whose new shapes <c>drawing.fillShapes</c> fills; callouts are always filled. The Shape Pen shares the Pen's style, which
    /// freehand ink paints without its fill, so the Pen carries the fill its recognized shapes take.
    /// </summary>
    private static bool FilledByDefault( Tool tool ) => tool is Tool.Rectangle or Tool.Ellipse or Tool.Polygon or Tool.Pen;

    /// <summary>A translucent box behind new text, dark under light ink and light under dark ink.</summary>
    private static Rgba TextBackdrop( Rgba ink ) =>
        (0.2126 * ink.R + 0.7152 * ink.G + 0.0722 * ink.B) / 255 > 0.5 ? new Rgba( 0, 0, 0, 160 ) : new Rgba( 255, 255, 255, 200 );

    private static RedactionMode ConfiguredRedaction( DefaultRedactionStyle style ) => style switch
    {
        DefaultRedactionStyle.Blur => RedactionMode.Blur,
        DefaultRedactionStyle.Pixelate => RedactionMode.Pixelate,
        DefaultRedactionStyle.BlackOut => RedactionMode.BlackOut,
        _ => RedactionMode.Secure
    };

    private static ArrowDefaults ConfiguredArrow( DrawingConfig drawing )
    {
        return new( )
        {
            HeadLength = drawing.ArrowHeadLength,
            HeadAngle = drawing.ArrowHeadAngle,
            Style = drawing.ArrowStyle switch
            {
                DefaultArrowStyle.Pointy => ArrowStyle.Pointy,
                DefaultArrowStyle.Curved => ArrowStyle.Curved,
                _ => ArrowStyle.Standard
            },
            Heads = drawing.ArrowHeads switch
            {
                DefaultArrowHeads.Start => ArrowHeads.Start,
                DefaultArrowHeads.Both => ArrowHeads.Both,
                _ => ArrowHeads.End
            }
        };
    }
}
