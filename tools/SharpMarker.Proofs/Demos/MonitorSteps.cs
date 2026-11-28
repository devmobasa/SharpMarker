using System.Text.Json.Nodes;
using SkiaSharp;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>Steps the multi-monitor proofs share: a second output, the application with Use several monitors on, and what they observe.</summary>
internal static class MonitorSteps
{
    internal const string Second = "SECOND";

    /// <summary>Adds the headless SECOND output and places it with a Hyprland <c>hl.monitor</c> rule such as its mode, position and scale.</summary>
    internal static async Task AddSecond( OwnedOverlay overlay, string monitor )
    {
        if ( overlay.Nested is Compositors.ContainerCompositor )
        {
            var placement = Compositors.MonitorPlacement.Parse( monitor );
            await overlay.AddOutput( overlay.SecondOutput, placement.Width, placement.Height, placement.Left, placement.Top,
                placement.Scale, placement.Transform ).ConfigureAwait( false );

            return;
        }

        await overlay
            .Nested.Control( ["output", "create", "headless", Second] )
            .ConfigureAwait( false );

        await overlay
            .Eval( "hl.monitor({output=\"SECOND\"," + monitor + "})" )
            .ConfigureAwait( false );
    }

    /// <summary>
    /// The application on a whiteboard with Use several monitors on, its session kept in memory and, when given, screenshots saved to
    /// <paramref name="captures"/> without drawings; it returns once a layer surface shows on every named output.
    /// </summary>
    internal static async Task<(OverlayApp App, string Config)> Launch( OwnedOverlay overlay, string name, string? captures, string[] outputs,
        CancellationToken cancellation )
    {
        var settings = new JsonObject
        {
            [ToolingTokens.PropertyNames.SchemaVersion] = 1,
            [PropertyNames.Overlay] = new JsonObject { [PropertyNames.DefaultMode] = "whiteboard", [LocalNames.UseSeveralMonitors] = true },
            [PropertyNames.Toolbar] = new JsonObject { [PropertyNames.IdleFade] = false },
            [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false }
        };

        if ( captures is not null )
        {
            settings[PropertyNames.Capture] = new JsonObject
            {
                [PropertyNames.IncludeDrawings] = false,
                [ToolingTokens.PropertyNames.ScreenshotDirectory] = captures,
                [PropertyNames.FilenameTemplate] = "capture",
                [ToolingTokens.PropertyNames.AllowPortalFallback] = false
            };
        }

        var config = overlay.Config( name, settings );
        var app = await overlay
            .Launch( "app", [CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config], cancellation: cancellation )
            .ConfigureAwait( false );

        await OwnedOverlay
            .WaitAsync( ( ) => MappedOn( overlay, outputs ), app.Process, "A layer surface on " + string.Join( " and ", outputs ),
                cancellation: cancellation )
            .ConfigureAwait( false );

        await FocusDrawing( overlay, app, cancellation )
            .ConfigureAwait( false );

        return (app, config);
    }

    /// <summary>Sway's initial on-demand map needs a press. A disabled Undo takes focus without changing the document.</summary>
    internal static async Task FocusDrawing( OwnedOverlay overlay, OverlayApp app, CancellationToken cancellation )
    {
        if ( overlay.Options.Compositor != Compositors.ContainerCompositor.Sway )
        {
            return;
        }

        var before = await app.Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        if ( before.State["KeyboardFocused"]?.GetValue<bool>( ) == true )
        {
            return;
        }

        Proof.Require( before.State["UndoSteps"]?.GetValue<int>( ) == 0, "The startup focus press requires disabled Undo." );
        await overlay.Click( before.Nodes( "toolbar:edit.undo" ).Single( ), cancellation: cancellation )
            .ConfigureAwait( false );

        var after = await app
            .SnapshotUntil( snapshot => snapshot.State["KeyboardFocused"]?.GetValue<bool>( ) == true,
                "The first overlay press focuses its on-demand surface", cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( JsonNode.DeepEquals( before.Document, after.Document ), "The startup focus press must not change the document." );
    }

    internal static int Monitored( AppSnapshot snapshot ) => snapshot.State[LocalNames.Monitors]?.GetValue<int>( ) ?? 1;

    internal static string? ActiveOutput( AppSnapshot snapshot ) => snapshot.State[LocalNames.ActiveOutput]?.GetValue<string>( );

    /// <summary>Whether the overlay's layer surface is mapped on every named output.</summary>
    internal static async Task<bool> MappedOn( OwnedOverlay overlay, string[] outputs )
    {
        if ( overlay.Nested is Compositors.ContainerCompositor )
        {
            return await overlay.ApplicationReadyOnOutputs( outputs ).ConfigureAwait( false );
        }

        var layers = await overlay
            .Query( "layers" )
            .ConfigureAwait( false );

        return outputs.All( output => HasOverlay( layers?[output] ) );
    }

    private static bool HasOverlay( JsonNode? monitor ) => monitor?[PropertyNames.Levels]
                                                               ?.AsObject( )
                                                               .Any( level => level.Value?.AsArray( )
                                                                   .Any( item => item?[PropertyNames.Namespace]
                                                                                     ?.GetValue<string>( ) ==
                                                                                 ConfigTokens.ProtocolNames.AppId ) ==
                                                                              true ) ==
                                                           true;

    /// <summary>The sum of a pixel's channels below which it reads as ink on the whiteboard.</summary>
    private const int InkChannelSum = 300;

    /// <summary>A dark pixel on the whiteboard: the default black ink.</summary>
    internal static bool IsInk( SKColor color ) => color.Red + color.Green + color.Blue < InkChannelSum;

    /// <summary>Whether an output's screenshot shows ink at a logical point, scaled to its pixels.</summary>
    internal static async Task<bool> InkedAt( OwnedOverlay overlay, string output, string name, (int X, int Y) point, double scale,
        CancellationToken cancellation )
    {
        using var image = Png.Load( await overlay
            .Screenshot( name, cancellation, output: output )
            .ConfigureAwait( false ) );

        return IsInk( image.GetPixel( ( int ) Math.Round( point.X * scale ), ( int ) Math.Round( point.Y * scale ) ) );
    }
}

file static class LocalNames
{
    internal const string ActiveOutput = "ActiveOutput";

    internal const string Monitors = "Monitors";

    internal const string UseSeveralMonitors = "useSeveralMonitors";
}
