using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using SharpMarker.Tooling;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Validation;

/// <summary>
/// The overlay validation: full-frame live-versus-offscreen pixel proofs at scales 1, 2 and 1.25, the settled zoom/pan proof, the
/// application demo, the shutdown-draft, mode-reload and activation-token proofs, and then the live acceptance scenarios.
/// Each part runs in an owned compositor of its own and keeps its evidence and result.json in its own folder.
/// </summary>
internal static class OverlayValidation
{
    internal const string DiagnosticsOption = "--diagnostics-app";

    internal static readonly Proof Proof = new( ProofGroups.Validate, "overlay",
        "Live-versus-offscreen pixels, zoom/pan, the app demo, shutdown, reload and token checks, then the acceptance scenarios.", [DiagnosticsOption], [], [],
        Run );

    private static readonly JsonSerializerOptions Indented = new( ) { WriteIndented = true };

    private static readonly double[] Scales = [1, 2, 1.25];

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        var diagnostics = options.PathOption( DiagnosticsOption )!;
        foreach ( var scale in Scales )
        {
            await PixelProofs
                .Pixels( options, diagnostics, scale, cancellation )
                .ConfigureAwait( false );
        }

        await PixelProofs
            .ZoomPan( options, diagnostics, cancellation )
            .ConfigureAwait( false );

        await AppDemo
            .Run( options, cancellation )
            .ConfigureAwait( false );

        await Lifecycle
            .ShutdownDrafts( options, cancellation )
            .ConfigureAwait( false );

        await Lifecycle
            .ModeReload( options, cancellation )
            .ConfigureAwait( false );

        await Lifecycle
            .ActivationToken( options, cancellation )
            .ConfigureAwait( false );

        var scenarios = await LiveScenarios
            .Run( options, diagnostics, cancellation )
            .ConfigureAwait( false );

        Console.WriteLine( "Scale 1/2/1.25 full-frame pixel proofs, settled zoom/pan and the application demo passed in the owned compositor" );

        return new JsonObject
        {
            [PropertyNames.Context] = "owned headless compositor",
            [LocalNames.PixelScales] = new JsonArray( [.. Scales.Select( scale => JsonValue.Create( scale ) )] ),
            [LocalNames.Folders] = new JsonArray( [
                .. Scales.Select( scale => JsonValue.Create( PixelProofs.Folder( scale ) ) ), ProtocolNames.ZoomPan, "demo",
                ProtocolNames.ShutdownDrafts, ProtocolNames.ModeReload, ProtocolNames.ActivationToken, "acceptance"
            ] ),
            [LocalNames.AcceptanceScenarios] = scenarios,
            [LocalNames.DiagnosticsBinary] = Path.GetFileName( diagnostics ),
            [LocalNames.DiagnosticsBinarySha256] = MeasurementProvenance.HashFile( diagnostics )
        };
    }

    /// <summary>The application the demo and lifecycle proofs run: <c>--app</c>, or else this checkout's managed Release build.</summary>
    internal static string Application( ProofOptions options ) =>
        options.Application ?? Path.Combine( options.Root, LocalNames.SrcSharpMarkerAppBinReleaseNet110SharpMarkerAppDll );

    /// <summary>A configuration with this autosave interval, an optional default font size, and no toolbar idle fade or palette landing.</summary>
    internal static JsonObject Settings( int autosaveSeconds, int? fontSize = null )
    {
        var settings = new JsonObject { [ToolingTokens.PropertyNames.SchemaVersion] = 1 };
        if ( fontSize is { } size )
        {
            settings[PropertyNames.Drawing] = new JsonObject { [PropertyNames.FontSize] = size };
        }

        settings[PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.AutosaveSeconds] = autosaveSeconds };

        // The live frame is compared with a reference rendered a moment earlier, so nothing may animate on its own: the idle toolbar's fade and
        // the palette's landing would be caught at different moments. Their own tests cover them.
        settings[PropertyNames.Toolbar] = new JsonObject { [PropertyNames.IdleFade] = false };
        settings[PropertyNames.Overlay] = new JsonObject { [LocalNames.AnimatePalette] = false };

        return settings;
    }

    internal static string Text( double value ) => value.ToString( CultureInfo.InvariantCulture );

    /// <summary>A JSON number, whether it was parsed from a file or built in memory as an integer.</summary>
    internal static double Number( JsonNode? node ) =>
        node is null ? throw new InvalidDataException( "A receipt number is missing." ) : JsonSerializer.Deserialize<double>( node );

    internal static void Write( string path, JsonNode node ) => File.WriteAllText( path, node.ToJsonString( Indented ) + "\n" );

    internal static JsonObject Read( string path ) => JsonNode
                                                          .Parse( File.ReadAllText( path ) )
                                                          ?.AsObject( ) ??
                                                      throw new InvalidDataException( "Empty " + path );

    /// <summary>A session file the application may still be writing: null until a complete one is there.</summary>
    internal static JsonObject? TryRead( string path )
    {
        try
        {
            return File.Exists( path ) ? Read( path ) : null;
        }
        catch ( JsonException )
        {
            return null;
        }
        catch ( IOException )
        {
            return null;
        }
    }

    /// <summary>The page the session shows, which a launch mode or a board key chose.</summary>
    internal static JsonObject ShownScene( JsonObject session ) => SceneShapes.ActiveScene( session );

    /// <summary>Whether any geometry in the pool holds this text.</summary>
    internal static bool HasText( JsonObject session, string text ) =>
        session[ToolingTokens.PropertyNames.GeometryPool]!
            .AsObject( )
            .Any( pair => pair
                              .Value?[PropertyNames.Text]
                              ?.GetValue<string>( ) ==
                          text );
}

file static class LocalNames
{
    internal const string AcceptanceScenarios = "acceptance_scenarios";

    internal const string AnimatePalette = "animatePalette";

    internal const string DiagnosticsBinary = "diagnostics_binary";

    internal const string DiagnosticsBinarySha256 = "diagnostics_binary_sha256";

    internal const string Folders = "folders";

    internal const string PixelScales = "pixel_scales";

    internal const string SrcSharpMarkerAppBinReleaseNet110SharpMarkerAppDll = "src/SharpMarker.App/bin/Release/net11.0/SharpMarker.App.dll";
}
