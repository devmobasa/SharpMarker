using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Services.Persistence;

namespace SharpMarker.OverlayProbe;

internal static class ProbeData
{
    internal static Session Seed( int count, Size2 size )
    {
        if ( count is < 0 or > 10_000 )
        {
            throw new ArgumentOutOfRangeException( nameof( count ) );
        }

        // A page of its own on a white board, shown.
        var board = new Board( new( LocalNames.ProbeBoard ), LocalNames.ProbeBoardName, BoardLook.Solid( new( 255, 255, 255 ) ), null, BoardPen.Keep, false );
        var session = DocumentEdits.Create( BoardEdits.Create( Session.Create( ), board ).Value, board.Id ).Value;

        var shapes = Enumerable
            .Range( 0, count )
            .Select( index => ( Shape ) new StrokeShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 100 + index % 100 * (size.Width - 200) / 100, 300 + index / 100 * (size.Height - 400) / 100 ), 0 ),
                Style = session.Tools.StyleFor( Tool.Pen ) with { Width = 1 },
                Points = [new( 0, 0 ), new( 4, 3 ), new( 8, 0 ), new( 12, 3 )]
            } )
            .ToImmutableArray( );

        var page = session.Document.Active with { Shapes = shapes };

        return session with { Document = session.Document with { Scenes = session.Document.Scenes.Replace( session.Document.Active, page ) } };
    }

    internal static void WriteState( InteractionController controller, string path )
    {
        File.WriteAllBytes( path + LocalNames.SessionJson, SessionCodec.Encode( controller.State.Session, 0, LocalNames.ProbeAssets, DateTimeOffset.UtcNow ) );
        var state = new ProbeState( controller
                .State.Selection.Select( id => id.Value )
                .ToArray( ), controller.State.Viewport, controller.State.Session.Histories.Values.Sum( history => history.Undo.Length ),
            controller.IsViewGestureActive );

        File.WriteAllBytes( path + LocalNames.StateJson, JsonSerializer.SerializeToUtf8Bytes( state, ProbeJson.Default.ProbeState ) );
        var nodes = controller
            .Build( )
            .Select( node => new ProbeNode( node.Key.Owner, node.Payload.GetType( )
                    .Name, (node.Payload as WidgetVisual)?.Label, node.Bounds.Left, node.Bounds.Top, node.Bounds.Right, node.Bounds.Bottom,
                (node.Payload as WidgetVisual)?.Value ) )
            .ToArray( );

        File.WriteAllBytes( path + LocalNames.UiJson, JsonSerializer.SerializeToUtf8Bytes( nodes, ProbeJson.Default.ProbeNodeArray ) );
    }
}

internal sealed record ProbeNode( string Key, string Kind, string? Label, float Left, float Top, float Right, float Bottom, float? Value );

internal sealed record ProbeState( Guid[] Selection, Viewport Viewport, int UndoSteps, bool Transient );

[JsonSerializable( typeof( ProbeState ) )]
[JsonSerializable( typeof( ProbeNode[] ) )]
internal partial class ProbeJson : JsonSerializerContext;

file static class LocalNames
{
    internal const string ProbeAssets = "probe.assets";

    internal const string ProbeBoard = "probe";

    internal const string ProbeBoardName = "Probe";

    internal const string SessionJson = ".session.json";

    internal const string StateJson = ".state.json";

    internal const string UiJson = ".ui.json";
}
