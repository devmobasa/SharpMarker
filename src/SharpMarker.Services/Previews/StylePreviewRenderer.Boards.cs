using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Rendering;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Services.Previews;

public sealed partial class StylePreviewRenderer
{
    /// <summary>The shipped looks, read from the same definitions the overlay offers in New board.</summary>
    public static ImmutableArray<BoardTemplateConfig> ShippedBoards { get; } = [.. BoardTemplates.Definitions.Select( Template )];

    /// <summary>The desktop's defaults, needed only when Settings edits an explicit override that already exists.</summary>
    public static BoardTemplateConfig DesktopBoard { get; } = Template( BoardTemplates.Overlay );

    /// <summary>Resolves a shipped id through the draft's overrides, exactly as a new overlay board does.</summary>
    public RasterPixels RenderBoard( string id, AppConfig draft, int width, int height, double scale )
    {
        ObjectDisposedException.ThrowIf( _disposed, this );

        var template = draft.Boards.Templates.FirstOrDefault( template => template.Id == id );
        if ( template is { IsValid: false } )
        {
            return RenderBoardPlaceholder( template.Color, width, height, scale );
        }

        var board = FindBoard( id, draft.Boards );
        if ( board is null )
        {
            return RenderBoardPlaceholder( template?.Color, width, height, scale );
        }

        return RenderBoard( board, draft, width, height, scale );
    }

    /// <summary>A template draft, including an unsaved look, through the overlay's configuration mapping and painters.</summary>
    public RasterPixels RenderBoard( BoardTemplateConfig template, AppConfig draft, int width, int height, double scale )
    {
        var boards = draft.Boards with { Templates = [template] };

        return RenderBoard( template.Id, draft with { Boards = boards }, width, height, scale );
    }

    private RasterPixels RenderBoardPlaceholder( string? hex, int width, int height, double scale )
    {
        var color = Rgba.TryParseHex( hex, out var parsed ) ? parsed : DrawingColors.Named( ConfigTokens.TokenNames.White );
        var scene = Scene.Create( BoardTemplates.Whiteboard.Name );
        var viewport = new Viewport( new( width, height ) );

        return DocumentRaster.RenderPixels( scene, new( color, null ), viewport, width, height, scale, _ => null, _ => null, text: _text );
    }

    private static Board? FindBoard( string id, BoardsConfig boards )
    {
        if ( id == BoardId.Overlay.Value )
        {
            return BoardTemplates.Overlay;
        }

        return ConfiguredBoards
            .Definitions( boards )
            .FirstOrDefault( board => board.Id.Value == id );
    }

    private RasterPixels RenderBoard( Board board, AppConfig draft, int width, int height, double scale )
    {
        var scene = StylePreviewScene.BuildBoard( board, draft, width, height );
        var backdrop = Backdrop.Of( board.Look, scene.Background );
        var colors = InkColors.For( ColorProfile.Normal, draft.Drawing.StrokeHalo ).WithTextHalo( draft.Drawing.TextHaloColor );
        var viewport = new Viewport( new( width, height ) );

        return DocumentRaster.RenderPixels( scene, backdrop, viewport, width, height, scale, _ => null, _ => null, colors: colors, text: _text );
    }

    private static BoardTemplateConfig Template( Board board ) => new( )
    {
        Id = board.Id.Value,
        Name = board.Name,
        Color = board.Look.Color?.ToHex( ),
        Paper = PaperToken( board.Look.Paper.Kind ),
        Spacing = board.Look.Paper.Spacing,
        PenColor = board.Pen.Color?.ToHex( ),
        PenContrast = board.Pen.AutoContrast,
        Pinned = board.Pinned,
        Persist = board.Persist
    };

    private static string PaperToken( PaperKind paper ) => paper switch
    {
        PaperKind.Grid => BoardPaperNames.Grid,
        PaperKind.Dots => BoardPaperNames.Dots,
        PaperKind.Lines => BoardPaperNames.Lines,
        PaperKind.IsometricLines => ConfigTokens.ProtocolNames.IsometricLines,
        PaperKind.IsometricDots => ConfigTokens.ProtocolNames.IsometricDots,
        _ => ConfigTokens.TokenNames.Plain
    };
}
