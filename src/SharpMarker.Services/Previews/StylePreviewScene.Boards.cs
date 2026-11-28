using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Sessions;

namespace SharpMarker.Services.Previews;

public static partial class StylePreviewScene
{
    private const string BoardSampleText = "Aa";

    private const float BoardStrokeLeft = 0.12f;

    private const float BoardStrokeBottom = 0.65f;

    private const float BoardStrokeWidth = 0.42f;

    private const float BoardStrokeHeight = 0.3f;

    private const float BoardTextLeft = 0.66f;

    private const float BoardTextTop = 0.3f;

    private const float WaveWidth = 202;

    private const float WaveHeight = 54;

    /// <summary>Paper remains at 100% zoom; only the sample's geometry fits the allocated logical box.</summary>
    internal static Scene BuildBoard( Board board, AppConfig draft, int width, int height )
    {
        var tools = SessionDefaults.DefaultTools( draft );
        var pen = tools.StyleFor( Tool.Pen );
        var color = board.Pen.For( board.Look ) ?? pen.Stroke;
        var style = pen with { Stroke = color };
        var points = Wave.Select( point => new Point2( point.X / WaveWidth * width * BoardStrokeWidth,
            point.Y / WaveHeight * height * BoardStrokeHeight ) ).ToImmutableArray( );

        var stroke = Stroke( style, StrokeKind.Pen, new( width * BoardStrokeLeft, height * BoardStrokeBottom ), points, tools.SmoothingPasses );
        var label = Text( BoardSampleText, style, tools.Text, new( width * BoardTextLeft, height * BoardTextTop ) );

        return Scene.Create( board.Name, board: board.Id ) with { Shapes = [stroke, label] };
    }
}
