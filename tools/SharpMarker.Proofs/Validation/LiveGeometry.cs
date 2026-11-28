using System.Text.Json.Nodes;
using SkiaSharp;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Validation;

/// <summary>Geometry checks of the acceptance scenarios that compare more than whole frames.</summary>
internal static class LiveGeometry
{
    /// <summary>
    /// A frame shown while a pan is held may differ a little from the sharp settled frame, but every strip the pan brings into view
    /// must be painted correctly: a sparse missing detail there cannot hide in the whole-frame average.
    /// </summary>
    public static JsonObject CheckTransientPan( SKBitmap held, SKBitmap sharp, int dx, int dy )
    {
        Proof.Require( (held.Width, held.Height) == (sharp.Width, sharp.Height), "The held and settled pan frames must have the same size" );
        var mean = Png.Difference( held, sharp ).Mean;

        Proof.Require( mean < 4, $"Transient pan differs excessively: {mean}" );
        var strips = new List<SKRectI>( );
        if ( dx != 0 )
        {
            strips.Add( new( dx > 0 ? 0 : sharp.Width + dx, 0, dx > 0 ? dx : sharp.Width, sharp.Height ) );
        }

        if ( dy != 0 )
        {
            strips.Add( new( 0, dy > 0 ? 0 : sharp.Height + dy, sharp.Width, dy > 0 ? dy : sharp.Height ) );
        }

        var maxima = new JsonArray( );
        foreach ( var strip in strips )
        {
            var maximum = Png.Difference( held, sharp, strip ).Maximum;

            maxima.Add( maximum );
            Proof.Require( maximum <= 4, $"Entering strip has missing or incorrect pixels: {maximum}" );
        }

        return new JsonObject { [ProtocolNames.MeanRgbaError] = mean, [ProtocolNames.EnteringStripMaxChannelError] = maxima };
    }

    /// <summary>Resizing a stroke from its corner keeps the opposite anchor and the aspect ratio, and reaches the expected size.</summary>
    public static void CheckStrokeResize( JsonObject before, JsonObject after, string selected, double width, double height )
    {
        var old = Shape( before, selected );
        var resized = Shape( after, selected );
        Proof.Require( JsonNode.DeepEquals( resized[ToolingTokens.PropertyNames.Placement], old[ToolingTokens.PropertyNames.Placement] ),
            "Resize must preserve the opposite anchor" );

        var points =
            after[ToolingTokens.PropertyNames.GeometryPool]![resized[ToolingTokens.PropertyNames.Geometry]!.GetValue<string>( )]![
                ToolingTokens.PropertyNames.Points]!.AsArray( );

        var expected = new[] { 0, 0, width, height };
        var reached = points.Count == expected.Length &&
                      points
                          .Select( ( point, index ) => OverlayValidation.Number( point ) == expected[index] )
                          .All( equal => equal );

        Proof.Require( reached, "Resize must preserve aspect and reach the expected size: " + points.ToJsonString( ) );
    }

    private static JsonObject Shape( JsonObject session, string id ) => SceneShapes
        .ActiveScene( session )[ToolingTokens.PropertyNames.Shapes]!
        .AsArray( )
        .OfType<JsonObject>( )
        .First( shape => shape[PropertyNames.Id]
                             ?.GetValue<string>( ) ==
                         id );
}
