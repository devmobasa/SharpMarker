using System.Text.Json.Nodes;
using SharpMarker.Tooling;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Validation;

/// <summary>
/// Startup and shutdown contracts of the application under test: the configured output, drafts committed on SIGTERM and SIGINT,
/// the startup mode surviving a configuration reload, and no activation token leaking into the output lookup.
/// </summary>
internal static class Lifecycle
{
    /// <summary>A missing preferred output refuses to start; typed drafts are saved on SIGTERM and SIGINT without Enter.</summary>
    public static async Task ShutdownDrafts( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, ProtocolNames.ShutdownDrafts, 1280, 720, cancellation: cancellation )
            .ConfigureAwait( false );

        var application = OverlayValidation.Application( options );
        var session = overlay.Private( ConfigTokens.EnvironmentNames.XDGSTATEHOME, LocalNames.DraftsWayscriber );
        var config = overlay.Config( ProtocolNames.ConfigJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Overlay] = new JsonObject { [ToolingTokens.PropertyNames.PreferredOutput] = LocalNames.MissingOutput }
            } );

        var rejected = await overlay
            .Launch( LocalNames.MissingOutput, [CliOptions.Active, CliOptions.Config, config, CliOptions.Session, session], diagnostics: false, mapped: false,
                application: application, cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( await rejected
                           .Exit( 8 )
                           .ConfigureAwait( false ) ==
                       1, "Configured output must take precedence over the focused output" );

        Proof.Require( !File.Exists( session ) &&
                       !await overlay
                           .Mapped( )
                           .ConfigureAwait( false ), "A refused start must neither create a session nor map an overlay" );

        overlay.Config( ProtocolNames.ConfigJson, Drafts( null ) );
        JsonObject? saved = null;
        foreach ( var (mode, ending, text) in new[]
                 {
                     ("whiteboard", HarnessSignal.Terminate, "TERM draft"), ("blackboard", HarnessSignal.Interrupt, "INT draft")
                 } )
        {
            var app = await overlay
                .Launch( mode, [CliOptions.Active, CliOptions.Session, session, CliOptions.Config, config, CliOptions.Mode, mode, CliOptions.Verbose],
                    new Dictionary<string, string> { [ToolingTokens.EnvironmentNames.WAYLANDDEBUG] = "client" }, diagnostics: false, application: application,
                    cancellation: cancellation )
                .ConfigureAwait( false );

            if ( mode == TokenNames.Whiteboard )
            {
                await overlay
                    .Type( "t" )
                    .ConfigureAwait( false );
            }

            await overlay
                .Gesture( "click " + (mode == TokenNames.Whiteboard ? "450 430" : "800 500"), cancellation: cancellation )
                .ConfigureAwait( false );

            // No Enter: shutdown must commit the active draft.
            await overlay
                .Type( text )
                .ConfigureAwait( false );

            if ( mode == TokenNames.Blackboard )
            {
                overlay.Config( ProtocolNames.ConfigJson, Drafts( "transparent" ) );
                await Task
                    .Delay( 800, cancellation )
                    .ConfigureAwait( false );
            }

            await overlay
                .Screenshot( mode + LocalNames.TypingPng )
                .ConfigureAwait( false );

            await app
                .Stop( ending, 10 )
                .ConfigureAwait( false );

            saved = OverlayValidation.Read( session );
            OverlayValidation.Write( Path.Combine( overlay.Output, mode + ToolingTokens.PathNames.Json ), saved );
            Proof.Require( OverlayValidation.HasText( saved, text ), $"{ending} must save the uncommitted draft \"{text}\"" );
            Proof.Require( SceneShapes
                               .ActiveScene( saved )[PropertyNames.Board]
                               ?.GetValue<string>( ) ==
                           mode, $"The {mode} launch must open the {mode} board" );
        }

        // Each launch opened its own board, and each board's page kept its draft.
        var pages = saved![ToolingTokens.PropertyNames.Document]![ToolingTokens.PropertyNames.Scenes]!
            .AsArray( )
            .OfType<JsonObject>( )
            .ToList( );

        Proof.Require( pages
            .Where( page => page[PropertyNames.Board]
                ?.GetValue<string>( ) is TokenNames.Whiteboard or TokenNames.Blackboard )
            .All( page => page[ToolingTokens.PropertyNames.Shapes]!.AsArray( )
                              .Count ==
                          1 ), "Each board's page must keep its saved draft" );

        Proof.Require( SceneShapes
                           .ActiveScene( saved )[PropertyNames.Board]
                           ?.GetValue<string>( ) ==
                       TokenNames.Blackboard, "An explicit --mode must open its board in the restored session, and survive the configuration reload" );

        OverlayValidation.Write( Path.Combine( overlay.Output, ToolingTokens.PathNames.ResultJson ),
            new JsonObject
            {
                [LocalNames.SigtermDraftSaved] = true,
                [LocalNames.SigintDraftSaved] = true,
                [LocalNames.ExplicitModeOpensItsBoard] = true,
                [LocalNames.ModeSurvivesConfigReload] = true,
                [LocalNames.PreferredOutputHonored] = true,
                [LocalNames.ExitCodes] = new JsonArray( 1, 0, 0 )
            } );
    }

    /// <summary>The startup mode is applied once: a configuration reload keeps the blackboard the user chose afterwards.</summary>
    public static async Task ModeReload( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, ProtocolNames.ModeReload, 1280, 720, cancellation: cancellation )
            .ConfigureAwait( false );

        var session = overlay.Private( ConfigTokens.EnvironmentNames.XDGSTATEHOME, LocalNames.ModeWayscriber );
        var config = overlay.Config( ProtocolNames.ConfigJson, OverlayValidation.Settings( 0 ) );
        var app = await overlay
            .Launch( "app", [CliOptions.Active, CliOptions.Mode, "whiteboard", CliOptions.Config, config, CliOptions.Session, session], diagnostics: false,
                application: OverlayValidation.Application( options ), cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Gesture( "drag 300 240 500 350 10", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.B, "ctrl" )
            .ConfigureAwait( false );

        foreach ( var fontSize in new[] { 24, 26 } )
        {
            overlay.Config( ProtocolNames.ConfigJson, OverlayValidation.Settings( 0, fontSize ) );
            await Task
                .Delay( 800, cancellation )
                .ConfigureAwait( false );
        }

        await app
            .Stop( HarnessSignal.Terminate, 10 )
            .ConfigureAwait( false );

        var board = SceneShapes
            .ActiveScene( OverlayValidation.Read( session ) )[PropertyNames.Board]
            ?.GetValue<string>( );

        Proof.Require( board == TokenNames.Blackboard, "Reload must keep the user on the blackboard: " + board );
        OverlayValidation.Write( Path.Combine( overlay.Output, ToolingTokens.PathNames.ResultJson ),
            new JsonObject { [LocalNames.StartupModeAppliedOnce] = true, [LocalNames.UserBackgroundSurvivesReload] = true } );
    }

    /// <summary>The output lookup runs hyprctl; a shim records that it ran without the application's activation token.</summary>
    public static async Task ActivationToken( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, ProtocolNames.ActivationToken, 640, 360, cancellation: cancellation )
            .ConfigureAwait( false );

        var hyprctl = overlay.Which( LocalNames.Hyprctl );
        var shim = Directory.CreateDirectory( Path.Combine( overlay.Nested.Root, PathNames.Bin ) ).FullName;

        var marker = overlay.Private( "TMPDIR", LocalNames.TokenInHelper );
        var helper = Path.Combine( shim, ToolingTokens.PathNames.Hyprctl );
        await File
            .WriteAllTextAsync( helper, "#!/bin/sh\nprintf \"%s\" \"${XDG_ACTIVATION_TOKEN-unset}\" > \"$TOKEN_MARKER\"\n" + "exec \"$REAL_HYPRCTL\" \"$@\"\n",
                cancellation )
            .ConfigureAwait( false );

        if ( OperatingSystem.IsLinux( ) )
        {
            File.SetUnixFileMode( helper, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
        }

        var config = overlay.Config( ProtocolNames.ConfigJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false }
            } );

        var app = await overlay
            .Launch( "app", [
                    CliOptions.Active, CliOptions.Config, config, CliOptions.Session,
                    overlay.Private( ConfigTokens.EnvironmentNames.XDGSTATEHOME, LocalNames.UnusedWayscriber )
                ],
                new Dictionary<string, string>
                {
                    [ToolingTokens.PropertyNames.PATH] = shim + ":" + overlay.Environment[ToolingTokens.PropertyNames.PATH],
                    [LocalNames.XDGACTIVATIONTOKEN] = LocalNames.OwnedToken,
                    [LocalNames.TOKENMARKER] = marker,
                    [LocalNames.REALHYPRCTL] = hyprctl
                }, diagnostics: false, mapped: false, application: OverlayValidation.Application( options ), cancellation: cancellation )
            .ConfigureAwait( false );

        await OwnedOverlay
            .WaitAsync( async ( ) => File.Exists( marker ) &&
                                     await overlay
                                         .Mapped( )
                                         .ConfigureAwait( false ), app.Process, "Output lookup and mapped overlay", cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( await File
                           .ReadAllTextAsync( marker, cancellation )
                           .ConfigureAwait( false ) ==
                       LocalNames.Unset, "Output lookup subprocess must not inherit the activation token" );

        await app
            .Stop( HarnessSignal.Terminate, 10 )
            .ConfigureAwait( false );

        OverlayValidation.Write( Path.Combine( overlay.Output, ToolingTokens.PathNames.ResultJson ),
            new JsonObject { [LocalNames.TokenUnsetBeforeLookup] = true } );
    }

    private static JsonObject Drafts( string? defaultMode )
    {
        var output = new JsonObject { [ToolingTokens.PropertyNames.PreferredOutput] = "TEST" };
        if ( defaultMode is not null )
        {
            output[PropertyNames.DefaultMode] = defaultMode;
        }

        return new JsonObject
        {
            [ToolingTokens.PropertyNames.SchemaVersion] = 1,
            [PropertyNames.Overlay] = output,
            [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.AutosaveSeconds] = 0 }
        };
    }
}

file static class LocalNames
{
    internal const string DraftsWayscriber = "drafts.wayscriber";

    internal const string ExitCodes = "exit_codes";

    internal const string ExplicitModeOpensItsBoard = "explicit_mode_opens_its_board";

    internal const string Hyprctl = "hyprctl";

    internal const string MissingOutput = "missing-output";

    internal const string ModeWayscriber = "mode.wayscriber";

    internal const string ModeSurvivesConfigReload = "mode_survives_config_reload";

    internal const string OwnedToken = "owned-token";

    internal const string PreferredOutputHonored = "preferred_output_honored";

    internal const string REALHYPRCTL = "REAL_HYPRCTL";

    internal const string SigintDraftSaved = "sigint_draft_saved";

    internal const string SigtermDraftSaved = "sigterm_draft_saved";

    internal const string StartupModeAppliedOnce = "startup_mode_applied_once";

    internal const string TokenInHelper = "token-in-helper";

    internal const string TOKENMARKER = "TOKEN_MARKER";

    internal const string TokenUnsetBeforeLookup = "token_unset_before_lookup";

    internal const string TypingPng = "-typing.png";

    internal const string Unset = "unset";

    internal const string UnusedWayscriber = "unused.wayscriber";

    internal const string UserBackgroundSurvivesReload = "user_background_survives_reload";

    internal const string XDGACTIVATIONTOKEN = "XDG_ACTIVATION_TOKEN";
}
