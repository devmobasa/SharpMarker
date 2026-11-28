using System.Text.Json.Nodes;
using SharpMarker.Proofs.Measurements;
using SharpMarker.Tooling;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

internal static partial class Phase7Daemon
{
    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, 1280, 720, cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 2 700", cancellation )
            .ConfigureAwait( false );

        var config = overlay.Config( LocalNames.DaemonJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = true, [ToolingTokens.PropertyNames.AutosaveSeconds] = 60 }
            } );

        var daemon = new Daemon( overlay, config, cancellation );
        await daemon
            .StartHidden( )
            .ConfigureAwait( false );

        var saved = await daemon
            .SaveOnHide( )
            .ConfigureAwait( false );

        var shown = await daemon
            .Snapshot( )
            .ConfigureAwait( false );

        Proof.Require(
            JsonNode.DeepEquals( shown.Document[ToolingTokens.PropertyNames.Scenes],
                saved[ToolingTokens.PropertyNames.Document]![ToolingTokens.PropertyNames.Scenes] ), "Showing the daemon again must keep the saved drawing" );

        await overlay
            .Screenshot( LocalNames.ShownAgainPng )
            .ConfigureAwait( false );

        var frozenCaptures = await daemon
            .OpenFrozen( )
            .ConfigureAwait( false );

        var copy = await daemon
            .SaveAs( )
            .ConfigureAwait( false );

        await daemon
            .RenameThenHide( copy )
            .ConfigureAwait( false );

        await daemon
            .FailedOpen( )
            .ConfigureAwait( false );

        await daemon
            .Exit( copy )
            .ConfigureAwait( false );

        return new JsonObject
        {
            [LocalNames.HiddenStart] = true,
            [LocalNames.SingleInstance] = true,
            [LocalNames.ActiveForwardsShowOnly] = true,
            [LocalNames.UserExitHasNoCompositorWarning] = true,
            [LocalNames.SaveOnHide] = true,
            [LocalNames.TypedTextCommitted] = true,
            [LocalNames.ModelPreservedAfterShow] = true,
            [LocalNames.ToggleFrozenOpensVerifiedFreeze] = true,
            [LocalNames.ToggleFrozenCaptures] = frozenCaptures,
            [LocalNames.ToggleFrozenFirstFrameRestoresTheFreeze] = true,
            [LocalNames.ToggleFrozenExplicitAfterZoom] = true,
            [LocalNames.PlainShowStartsLiveWithoutCapture] = true,
            [LocalNames.SaveAs] = true,
            [LocalNames.RenameThenImmediateHideAdoptsDestination] = true,
            [LocalNames.FailedOpenPreservesTheSessionAndCleanExit] = true,
            [ProtocolNames.SigtermExit] = 0
        };
    }
}

file static class LocalNames
{
    internal const string ActiveForwardsShowOnly = "active_forwards_show_only";

    internal const string DaemonJson = "daemon.json";

    internal const string FailedOpenPreservesTheSessionAndCleanExit = "failed_open_preserves_the_session_and_clean_exit";

    internal const string HiddenStart = "hidden_start";

    internal const string ModelPreservedAfterShow = "model_preserved_after_show";

    internal const string PlainShowStartsLiveWithoutCapture = "plain_show_starts_live_without_capture";

    internal const string RenameThenImmediateHideAdoptsDestination = "rename_then_immediate_hide_adopts_destination";

    internal const string SaveAs = "save_as";

    internal const string SaveOnHide = "save_on_hide";

    internal const string ShownAgainPng = "shown-again.png";

    internal const string SingleInstance = "single_instance";

    internal const string ToggleFrozenCaptures = "toggle_frozen_captures";

    internal const string ToggleFrozenExplicitAfterZoom = "toggle_frozen_explicit_after_zoom";

    internal const string ToggleFrozenFirstFrameRestoresTheFreeze = "toggle_frozen_first_frame_restores_the_freeze";

    internal const string ToggleFrozenOpensVerifiedFreeze = "toggle_frozen_opens_verified_freeze";

    internal const string TypedTextCommitted = "typed_text_committed";

    internal const string UserExitHasNoCompositorWarning = "user_exit_has_no_compositor_warning";
}
