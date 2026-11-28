using System.Text.Json.Nodes;
using SharpMarker.Tooling;
using SkiaSharp;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Validation;

/// <summary>
/// The application demo with the application under test, normally the Native AOT build: draw, undo and redo, move, type, reload the
/// configuration, change the toolbar, then restore the session after a restart and require it unchanged.
/// </summary>
internal static class AppDemo
{
    private static readonly string[] ExpectedTypes = ["stroke", "arrow", "text"];

    public static async Task Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, "demo", 1280, 720, cancellation: cancellation )
            .ConfigureAwait( false );

        var output = overlay.Output;
        var application = OverlayValidation.Application( options );
        var session = overlay.Private( ConfigTokens.EnvironmentNames.XDGSTATEHOME, ProtocolNames.DemoWayscriber );
        var config = overlay.Config( ProtocolNames.ConfigJson, OverlayValidation.Settings( 2 ) );
        string[] arguments = [CliOptions.Active, CliOptions.Mode, "whiteboard", CliOptions.Session, session, CliOptions.Config, config, CliOptions.Verbose];
        var app = await overlay
            .Launch( "app", arguments,
                new Dictionary<string, string> { [LocalNames.DOTNETGCgen0size] = "0x20000", [ToolingTokens.EnvironmentNames.WAYLANDDEBUG] = "client" },
                diagnostics: false, application: application, cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( !File.Exists( session ), "Unused startup must not create a session" );
        await overlay
            .Screenshot( LocalNames.Value01StartPng )
            .ConfigureAwait( false );

        await Draw( overlay, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Type( "t" )
            .ConfigureAwait( false );

        await overlay
            .Gesture( "click 450 430", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Type( "Wayscriber" )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.Return )
            .ConfigureAwait( false );

        await overlay
            .Gesture( "warp 2 660", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( LocalNames.Value04TextPng )
            .ConfigureAwait( false );

        await OwnedOverlay
            .Wait( ( ) => OverlayValidation.TryRead( session ) is { } stored &&
                          Types( stored )
                              .SequenceEqual( ExpectedTypes ), app.Process, "Autosaved stroke, arrow and text", cancellation: cancellation )
            .ConfigureAwait( false );

        var saved = OverlayValidation.Read( session );
        Proof.Require( OverlayValidation
                           .ShownScene( saved )[ToolingTokens.PropertyNames.Shapes]![1]![ToolingTokens.PropertyNames.Placement]![ToolingTokens.PropertyNames.X]!
                           .GetValue<double>( ) ==
                       630, "A real selection drag must move the arrow" );

        Proof.Require( Types( saved )
            .SequenceEqual( ExpectedTypes ), "The session must hold a stroke, an arrow and text" );

        Proof.Require( OverlayValidation.HasText( saved, "Wayscriber" ), "The typed text must be saved" );
        OverlayValidation.Write( Path.Combine( output, LocalNames.SavedSessionJson ), saved );
        overlay.Config( ProtocolNames.ConfigJson, OverlayValidation.Settings( 2, 26 ) );
        await Task
            .Delay( 800, cancellation )
            .ConfigureAwait( false );

        // Moving the toolbar by its grip persists the preferences; the grip sits left of the centred toolbar.
        await overlay
            .Gesture( "drag 286 29 338 124 15\nwarp 2 660", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( LocalNames.Value05PreferencesPng )
            .ConfigureAwait( false );

        await app
            .Stop( HarnessSignal.Terminate, 10 )
            .ConfigureAwait( false );

        saved = OverlayValidation.Read( session );
        Proof.Require( saved[PropertyNames.Tools]?[PropertyNames.Text]?[PropertyNames.Size]
                           ?.GetValue<double>( ) ==
                       26, "Live configuration reload must change drawing defaults" );

        var preferences = overlay.Private( ConfigTokens.EnvironmentNames.XDGSTATEHOME, LocalNames.WayscriberUiJson );
        Proof.Require( File.Exists( preferences ), "Toolbar changes must persist preferences" );
        File.Copy( preferences, Path.Combine( output, ConfigTokens.PathNames.UiJson ), overwrite: true );
        OverlayValidation.Write( Path.Combine( output, LocalNames.FinalSessionJson ), saved );
        await Restore( overlay, arguments, application, session, saved, cancellation )
            .ConfigureAwait( false );

        OverlayValidation.Write( Path.Combine( output, ToolingTokens.PathNames.ResultJson ), new JsonObject
        {
            [PropertyNames.Context] = "owned headless compositor",
            [ToolingTokens.ProtocolNames.PhysicalDisplay] = false,
            [LocalNames.WritesConfinedToOwnedXdg] = true,
            [LocalNames.StartupUnused] = true,
            [ProtocolNames.SigtermExit] = 0,
            [LocalNames.RestoreSigintExit] = 0,
            [LocalNames.SavedShapes] = OverlayValidation
                .ShownScene( saved )[ToolingTokens.PropertyNames.Shapes]!.AsArray( )
                .Count
        } );
    }

    /// <summary>Draws a stroke and an arrow, requires undo to remove the arrow, redoes it and moves it with the selection tool.</summary>
    private static async Task Draw( OwnedOverlay overlay, CancellationToken cancellation )
    {
        await overlay
            .Gesture( "path 160,230 210,180 280,240 350,180 420,250", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Palette( "Arrow tool" )
            .ConfigureAwait( false );

        await overlay
            .Gesture( "drag 550 200 800 340 25\nwarp 2 660", cancellation: cancellation )
            .ConfigureAwait( false );

        var drawn = await overlay
            .Screenshot( LocalNames.Value02DrawPng )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.Z, "ctrl" )
            .ConfigureAwait( false );

        var undone = await overlay
            .Screenshot( LocalNames.Value03UndoPng )
            .ConfigureAwait( false );

        Proof.Require( ColorDiffers( drawn, undone, new SKRectI( 500, 150, 850, 400 ) ), "Undo must remove the arrow" );
        await overlay
            .Chord( PropertyNames.Z, "ctrl", "shift" )
            .ConfigureAwait( false );

        await overlay
            .Type( "v" )
            .ConfigureAwait( false );

        await overlay
            .Gesture( "drag 600 230 680 270 20\nwarp 2 660", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( LocalNames.Value04MovedPng )
            .ConfigureAwait( false );
    }

    /// <summary>Restarts with a changed configuration and requires the unused restored session to stay as it was saved.</summary>
    private static async Task Restore( OwnedOverlay overlay, string[] arguments, string application, string session, JsonObject saved,
        CancellationToken cancellation )
    {
        overlay.Config( ProtocolNames.ConfigJson, OverlayValidation.Settings( 2, 32 ) );
        var restarted = await overlay
            .Launch( "restart", arguments, diagnostics: false, application: application, cancellation: cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( 100, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( LocalNames.Value06RestoredPng )
            .ConfigureAwait( false );

        await restarted
            .Stop( HarnessSignal.Interrupt, 10 )
            .ConfigureAwait( false );

        var restored = OverlayValidation.Read( session );
        Proof.Require( JsonNode.DeepEquals( restored[PropertyNames.Tools], saved[PropertyNames.Tools] ), "Restore must preserve saved tools" );
        Proof.Require( JsonNode.DeepEquals( restored[ToolingTokens.PropertyNames.Document], saved[ToolingTokens.PropertyNames.Document] ),
            "Unused restored session must remain unchanged" );

        Proof.Require( JsonNode.DeepEquals( restored[LocalNames.History], saved[LocalNames.History] ), "Restore must preserve undo and redo" );
    }

    private static bool ColorDiffers( string first, string second, SKRectI box )
    {
        using var before = Png.Load( first );
        using var after = Png.Load( second );
        using var cropped = Png.Crop( before, box );
        using var compared = Png.Crop( after, box );

        return Png.ColorDiffers( cropped, compared );
    }

    private static IEnumerable<string?> Types( JsonObject session ) =>
        OverlayValidation
            .ShownScene( session )[ToolingTokens.PropertyNames.Shapes]!
            .AsArray( )
            .Select( shape => shape?[PropertyNames.Type]
                ?.GetValue<string>( ) );
}

file static class LocalNames
{
    internal const string DOTNETGCgen0size = "DOTNET_GCgen0size";

    internal const string FinalSessionJson = "final-session.json";

    internal const string History = "history";

    internal const string RestoreSigintExit = "restore_sigint_exit";

    internal const string SavedSessionJson = "saved-session.json";

    internal const string SavedShapes = "saved_shapes";

    internal const string WayscriberUiJson = "wayscriber/ui.json";

    internal const string StartupUnused = "startup_unused";

    internal const string Value01StartPng = "01-start.png";

    internal const string Value02DrawPng = "02-draw.png";

    internal const string Value03UndoPng = "03-undo.png";

    internal const string Value04MovedPng = "04-moved.png";

    internal const string Value04TextPng = "04-text.png";

    internal const string Value05PreferencesPng = "05-preferences.png";

    internal const string Value06RestoredPng = "06-restored.png";

    internal const string WritesConfinedToOwnedXdg = "writes_confined_to_owned_xdg";
}
