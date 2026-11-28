using System.Globalization;
using SharpMarker.Tooling;

namespace SharpMarker.Proofs;

/// <summary>Sessions written before an application starts, such as a scene of many strokes or recovery copies.</summary>
internal sealed partial class OwnedOverlay
{
    /// <summary>The Release build of the overlay probe, which writes seeded sessions.</summary>
    public static string SeedProbe( string root ) => Path.Combine( root, LocalNames.ToolsSharpMarkerOverlayProbeBinReleaseNet110SharpMarkerOverlayProbeDll );

    /// <summary>Writes a valid session of <paramref name="count"/> small strokes laid out for this logical size.</summary>
    public async Task Seed( string session, int count, int width, int height, CancellationToken cancellation = default )
    {
        var result = await ToolProcess
            .Run( Options.Dotnet, [
                SeedProbe( Options.Root ), LocalNames.Seed, session, count.ToString( CultureInfo.InvariantCulture ),
                width.ToString( CultureInfo.InvariantCulture ), height.ToString( CultureInfo.InvariantCulture )
            ], environment: Environment, timeout: TimeSpan.FromSeconds( 30 ), cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( result.ExitCode == 0, "The overlay probe could not seed a session; build it with -c Release: " + result.Error );
    }
}

file static class LocalNames
{
    internal const string Seed = "--seed";

    internal const string ToolsSharpMarkerOverlayProbeBinReleaseNet110SharpMarkerOverlayProbeDll =
        "tools/SharpMarker.OverlayProbe/bin/Release/net11.0/SharpMarker.OverlayProbe.dll";
}
