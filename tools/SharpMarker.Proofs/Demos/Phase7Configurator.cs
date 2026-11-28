using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using SharpMarker.Tooling;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>
/// Opens the real Configurator from the overlay with F11, saves a setting into the selected custom file, and proves the keyboard
/// returns to the overlay and the saved setting reloads. The Configurator is an X11 window on the owned compositor's own Xwayland.
/// </summary>
internal static class Phase7Configurator
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, LocalNames.Phase7Configurator, "Edit and save settings in the Configurator opened by F11.",
        [ProofOptions.AppOption], [], [], Run );

    private const string Title = "Wayscriber · Settings";

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        var companion = Proof.Companion( options.Application! );
        await using var overlay = await OwnedOverlay
            .Start( options, 1280, 900, cancellation: cancellation )
            .ConfigureAwait( false );

        // Only the display obtained from our compositor's child environment is admitted.
        await overlay
            .Xwayland( cancellation )
            .ConfigureAwait( false );

        var config = overlay.Config( LocalNames.EditorJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false }
            } );

        var app = await overlay
            .Launch( "app", [CliOptions.Active, CliOptions.Config, config],
                new Dictionary<string, string> { [ToolingTokens.EnvironmentNames.WAYLANDDEBUG] = "1" }, cancellation: cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( 100, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Press( LocalNames.F11 )
            .ConfigureAwait( false );

        await OwnedOverlay
            .WaitAsync( async ( ) => await Editor( overlay )
                .ConfigureAwait( false ) is not null, app.Process, "The Configurator window", 30, cancellation )
            .ConfigureAwait( false );

        RequireReleased( app.Log );
        var window = (await Editor( overlay )
            .ConfigureAwait( false ))!;

        await Task
            .Delay( 1000, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( LocalNames.SettingsPng )
            .ConfigureAwait( false );

        await HideStatusBarAndSave( overlay, window, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Eval( "hl.dispatch(hl.dsp.window.close())" )
            .ConfigureAwait( false );

        await OwnedOverlay
            .WaitAsync( async ( ) => await Editor( overlay )
                .ConfigureAwait( false ) is null, app.Process, "Closing the Configurator", cancellation: cancellation )
            .ConfigureAwait( false );

        await OwnedOverlay
            .WaitAsync( overlay.Mapped, app.Process, "The overlay after the Configurator", cancellation: cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( 400, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.F1 )
            .ConfigureAwait( false );

        await Task
            .Delay( 300, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( LocalNames.ReturnedHelpPng )
            .ConfigureAwait( false );

        var returned = await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( returned
            .Ui.OfType<JsonObject>( )
            .Any( node => node[PropertyNames.Key]
                              ?.GetValue<string>( )
                              .StartsWith( "help", StringComparison.Ordinal ) ==
                          true ), "Keyboard did not return to overlay" );

        // Completion notices are still visible when the status bar itself is disabled.
        await Task
            .Delay( 6500, cancellation )
            .ConfigureAwait( false );

        var settled = await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( !settled
            .Nodes( PropertyNames.Status )
            .Any( ), "Saved status-bar setting did not reload" );

        var written = JsonNode.Parse( await File
            .ReadAllTextAsync( config, cancellation )
            .ConfigureAwait( false ) );

        Proof.Require( written?[PropertyNames.Overlay]?[PropertyNames.ShowStatusBar]
                           ?.GetValue<bool>( ) ==
                       false, "Configurator did not save the selected custom file" );

        await app
            .Stop( HarnessSignal.Terminate )
            .ConfigureAwait( false );

        await using var binary = File.OpenRead( companion );

        return new JsonObject
        {
            [LocalNames.F11UnmapsOverlay] = true,
            [LocalNames.RealCompanionWindow] = true,
            [LocalNames.CustomConfigurationSaved] = true,
            [LocalNames.KeyboardReturns] = true,
            [LocalNames.SavedStatusSettingReloaded] = true,
            [ProtocolNames.CompanionSha256] = Convert.ToHexStringLower( await SHA256
                .HashDataAsync( binary, cancellation )
                .ConfigureAwait( false ) )
        };
    }

    private static async Task<JsonObject?> Editor( OwnedOverlay overlay ) => (await overlay
            .Query( "clients" )
            .ConfigureAwait( false ))
        ?.AsArray( )
        .OfType<JsonObject>( )
        .FirstOrDefault( client => client[PropertyNames.Title]
                                       ?.GetValue<string>( ) ==
                                   Title );

    /// <summary>
    /// Hyprland's layer inventory retains an unmapped layer object, so the overlay's own Wayland trace proves F11 attached a null
    /// buffer to the layer surface and that its keyboard focus left.
    /// </summary>
    private static void RequireReleased( string trace )
    {
        var surface = Regex
            .Matches( trace, ToolingTokens.RegexPatterns.GetLayerSurfaceWlSurfaceD, RegexOptions.CultureInvariant )
            .Last( )
            .Groups[1].Value;

        var attaches = Regex.Matches( trace, $@"wl_surface[#@]{surface}\.attach\(([^,]+),", RegexOptions.CultureInvariant );
        var focus = Regex
            .Matches( trace, ToolingTokens.RegexPatterns.WlKeyboardDEnterLeaveDSWlSurfaceD, RegexOptions.CultureInvariant )
            .Last( );

        Proof.Require( attaches.Count > 0 &&
                       attaches[^1]
                           .Groups[1].Value ==
                       TokenNames.Nil, "F11 must detach the overlay buffer for the companion" );

        Proof.Require( focus.Groups[1].Value == LocalNames.Leave && focus.Groups[2].Value == surface, "F11 must release overlay keyboard ownership" );
    }

    /// <summary>
    /// Overlay is the first section in the 216 px sidebar. Its status-bar switch is on the card's second row, at the control
    /// column's right edge; the page is at most 820 px wide, centred beside the sidebar with 32 px margins. Save appears at the save
    /// bar's right end once there is an unsaved edit.
    /// </summary>
    private static async Task HideStatusBarAndSave( OwnedOverlay overlay, JsonObject window, CancellationToken cancellation )
    {
        var x = window[PropertyNames.At]![0]!.GetValue<int>( );
        var y = window[PropertyNames.At]![1]!.GetValue<int>( );
        var width = window[PropertyNames.Size]![0]!.GetValue<int>( );
        var height = window[PropertyNames.Size]![1]!.GetValue<int>( );

        async Task Click( int left, int top )
        {
            await overlay
                .Point( $"warp {left} {top}\ndown\nup", cancellation )
                .ConfigureAwait( false );

            await Task
                .Delay( 100, cancellation )
                .ConfigureAwait( false );
        }

        await Click( x + 60, y + 93 )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( LocalNames.OverlayTabPng )
            .ConfigureAwait( false );

        var room = width - 216 - 64;
        var page = Math.Min( room, 820 );
        var cardRight = 216 + 32 + (room - page) / 2 + page;
        await Click( x + cardRight - 37, y + 188 )
            .ConfigureAwait( false );

        await Click( x + width - 56, y + height - 37 )
            .ConfigureAwait( false );

        await Task
            .Delay( 600, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( LocalNames.SavedSettingsPng )
            .ConfigureAwait( false );
    }
}

file static class LocalNames
{
    internal const string CustomConfigurationSaved = "custom_configuration_saved";

    internal const string EditorJson = "editor.json";

    internal const string F11 = "F11";

    internal const string F11UnmapsOverlay = "f11_unmaps_overlay";

    internal const string KeyboardReturns = "keyboard_returns";

    internal const string Leave = "leave";

    internal const string OverlayTabPng = "overlay-tab.png";

    internal const string Phase7Configurator = "phase7-configurator";

    internal const string RealCompanionWindow = "real_companion_window";

    internal const string ReturnedHelpPng = "returned-help.png";

    internal const string SavedSettingsPng = "saved-settings.png";

    internal const string SavedStatusSettingReloaded = "saved_status_setting_reloaded";

    internal const string SettingsPng = "settings.png";
}
