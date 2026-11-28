using System.Text.Json.Nodes;
using SharpMarker.Config;
using SharpMarker.Tooling;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>
/// Undo's shortcut changed from the command palette on a whiteboard. Ctrl+E asks for the key; Ctrl+K, the palette's own, is refused with
/// its command's name; Ctrl+Alt+U is taken, saved to the configuration and runs Undo at once, while Ctrl+Z no longer does.
/// </summary>
internal static class PaletteShortcuts
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, LocalNames.PaletteShortcuts, "Change Undo's shortcut from the palette and undo with it.",
        [ProofOptions.AppOption], [], [], Run );

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, 1280, 800, cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 640 700", cancellation )
            .ConfigureAwait( false );

        var config = overlay.Config( LocalNames.ShortcutsJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Overlay] = new JsonObject { [PropertyNames.DefaultMode] = "whiteboard" },
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false }
            } );

        var app = await overlay
            .Launch( "app", [CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config], cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.K, "ctrl" )
            .ConfigureAwait( false );

        await overlay
            .Type( "undo" )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.E, "ctrl" )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => Label( snapshot, LocalNames.ShortcutCaptureLine ) == LocalNames.ChangeTheShortcutForUndo, "The capture panel for Undo",
                cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( ProtocolNames.CapturePng )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.K, "ctrl" )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => Label( snapshot, LocalNames.ShortcutCaptureRefusal ) == LocalNames.CtrlKAlreadyRunsOpenCommandPalette,
                "Ctrl+K refused with its command", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( LocalNames.RefusedPng )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.U, "ctrl", "alt" )
            .ConfigureAwait( false );

        await OwnedOverlay
            .Wait( ( ) => Saved( config ) == LocalNames.CtrlAltU, app.Process, "Ctrl+Alt+U saved for Undo", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Press( ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 300 400\ndown\nmove 360 440\nmove 420 460\nup\nwarp 640 700", cancellation )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot.Shapes.Count == 1, "A stroke to undo", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.Z, "ctrl" )
            .ConfigureAwait( false );

        await Task
            .Delay( 300, cancellation )
            .ConfigureAwait( false );

        Proof.Require( (await app
                           .Snapshot( cancellation: cancellation )
                           .ConfigureAwait( false )).Shapes.Count ==
                       1, "Ctrl+Z must no longer undo" );

        await overlay
            .Chord( PropertyNames.U, "ctrl", "alt" )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot.Shapes.Count == 0, "Ctrl+Alt+U undoing", cancellation: cancellation )
            .ConfigureAwait( false );

        return new JsonObject
        {
            [LocalNames.CapturePanel] = true,
            [LocalNames.ConflictRefused] = true,
            [LocalNames.SavedToConfiguration] = true,
            [LocalNames.NewKeyUndoes] = true,
            [LocalNames.OldKeyDoesNot] = true
        };
    }

    private static string? Label( AppSnapshot snapshot, string key ) => snapshot
        .Nodes( key )
        .FirstOrDefault( )?[PropertyNames.Label]
        ?.GetValue<string>( );

    /// <summary>Undo's first key in the saved configuration, or null before it is there.</summary>
    private static string? Saved( string path )
    {
        try
        {
            return JsonNode
                .Parse( File.ReadAllText( path ) )?[ConfigTokens.PropertyNames.Keybindings]?[CommandIds.EditUndo]?[0]
                ?.GetValue<string>( );
        }
        catch ( Exception error ) when ( error is IOException or System.Text.Json.JsonException )
        {
            return null;
        }
    }
}

file static class LocalNames
{
    internal const string CapturePanel = "capture_panel";

    internal const string ChangeTheShortcutForUndo = "Change the shortcut for Undo";

    internal const string ConflictRefused = "conflict_refused";

    internal const string CtrlAltU = "Ctrl+Alt+U";

    internal const string CtrlKAlreadyRunsOpenCommandPalette = "Ctrl+K already runs Open command palette";

    internal const string NewKeyUndoes = "new_key_undoes";

    internal const string OldKeyDoesNot = "old_key_does_not";

    internal const string PaletteShortcuts = "palette-shortcuts";

    internal const string RefusedPng = "refused.png";

    internal const string SavedToConfiguration = "saved_to_configuration";

    internal const string ShortcutCaptureLine = "shortcut-capture:line";

    internal const string ShortcutCaptureRefusal = "shortcut-capture:refusal";

    internal const string ShortcutsJson = "shortcuts.json";
}
