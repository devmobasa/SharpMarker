using System.Text.Json.Nodes;
using SharpMarker.Tooling;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

internal static partial class SessionCli
{
    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, 1280, 720, cancellation: cancellation )
            .ConfigureAwait( false );

        var target = overlay.Private( "TMPDIR", ProtocolNames.LectureWayscriber );
        await overlay
            .Seed( target, 7, 1280, 720, cancellation )
            .ConfigureAwait( false );

        var seeded = JsonNode.Parse( await File
            .ReadAllTextAsync( target, cancellation )
            .ConfigureAwait( false ) )!;

        seeded[ToolingTokens.PropertyNames.Document]![ToolingTokens.PropertyNames.Scenes]![0]![PropertyNames.Background] =
            new JsonObject { [PropertyNames.Type] = "inherit" };

        await File
            .WriteAllTextAsync( target, seeded.ToJsonString( ), cancellation )
            .ConfigureAwait( false );

        var pictures = Directory.CreateDirectory( overlay.Private( "TMPDIR", "screenshots" ) ).FullName;

        var config = overlay.Config( ProtocolNames.SessionCliJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Overlay] = new JsonObject { [ToolingTokens.PropertyNames.PreferredOutput] = "TEST" },
                [PropertyNames.Session] =
                    new JsonObject { [PropertyNames.Path] = target, [ToolingTokens.PropertyNames.Save] = false, [PropertyNames.RestoreOnStart] = false },
                [PropertyNames.Capture] = new JsonObject
                {
                    [ToolingTokens.PropertyNames.ScreenshotDirectory] = pictures,
                    [PropertyNames.IncludeDrawings] = false,
                    [ToolingTokens.PropertyNames.AllowPortalFallback] = false,
                    [PropertyNames.ExitAfterCapture] = true
                }
            } );

        await FrozenCapture( overlay, config, target, pictures, cancellation )
            .ConfigureAwait( false );

        await PdfCapture( overlay, config, target, pictures, cancellation )
            .ConfigureAwait( false );

        await DaemonCapture( overlay, config, target, cancellation )
            .ConfigureAwait( false );

        await SourceContention( overlay, config, target, cancellation )
            .ConfigureAwait( false );

        await EscapedInfo( overlay, cancellation )
            .ConfigureAwait( false );

        await Resume( overlay, config, target, cancellation )
            .ConfigureAwait( false );

        var renamed = await Client( overlay, "rename", [CliOptions.RenameSession, "Lecture notes", CliOptions.SessionFile, target], cancellation )
            .ConfigureAwait( false );

        Proof.Require( renamed.Process.ExitCode == 0, "A CLI-opened named session must enter the catalogue and accept a display-name change" );
        var tools = await Client( overlay, ProtocolNames.ClearTools, [CliOptions.ClearToolState, CliOptions.SessionFile, target], cancellation )
            .ConfigureAwait( false );

        Proof.Require( tools.Process.ExitCode == 0, "Saved tools must reset after the named session stops" );
        var cleared = await Client( overlay, ProtocolNames.ClearStopped, [CliOptions.ClearSession, CliOptions.SessionFile, target], cancellation )
            .ConfigureAwait( false );

        Proof.Require( cleared.Process.ExitCode == 0 && !File.Exists( target ) && cleared.Log.Contains( "Recovery file:", StringComparison.Ordinal ),
            "A stopped session must clear into a recoverable copy" );

        var recovery = cleared
            .Log.Split( '\n' )
            .Single( line => line.StartsWith( "Recovery file: ", StringComparison.Ordinal ) )[15..]
            .Trim( );

        var recovered = await Client( overlay, ProtocolNames.RecoveryInfo, [CliOptions.SessionInfo, CliOptions.SessionFile, recovery], cancellation )
            .ConfigureAwait( false );

        Proof.Require( recovered.Process.ExitCode == 0 && recovered.Log.Contains( "Shapes: 7", StringComparison.Ordinal ),
            "The cleared session's recovery must remain readable with its drawing" );

        return new JsonObject
        {
            [ProtocolNames.FreezeStartsVerified] = true,
            [ProtocolNames.SessionFileForcesRestore] = true,
            [ProtocolNames.FileCaptureExitsCleanly] = true,
            [ProtocolNames.BoardPdfExitsCleanly] = true,
            [ProtocolNames.AllBoardsPdfHidesDaemon] = true,
            [ProtocolNames.FreezeOnEveryDaemonShow] = true,
            [ProtocolNames.ClipboardCaptureKeepsOverlayOpen] = true,
            [ProtocolNames.RunningClearRefused] = true,
            [ProtocolNames.SharedSessionClearRefusedAcrossProfiles] = true,
            [ProtocolNames.SourceContentionKeepsOwnerResponsive] = true,
            [ProtocolNames.RefusedSessionSwitchPreservesSharedRoot] = true,
            [ProtocolNames.SessionInfoEscapesControlCharacters] = true,
            [ProtocolNames.SessionInfoIsOffline] = true,
            [ProtocolNames.NoResumePreservesSavedRoot] = true,
            [ProtocolNames.ResumeForcesRestore] = true,
            [ProtocolNames.NamedSessionIsInCatalogue] = true,
            [ProtocolNames.RenameChangesCatalogueLabel] = true,
            [ProtocolNames.ClearToolStateSucceedsWhenStopped] = true,
            [ProtocolNames.StoppedClearKeepsRecovery] = true
        };
    }

    private static async Task EscapedInfo( OwnedOverlay overlay, CancellationToken cancellation )
    {
        var directory = Directory.CreateDirectory( overlay.Private( "TMPDIR", "inspection\nStatus: path" ) ).FullName;

        var target = Path.Combine( directory, PathNames.DrawingWayscriber );
        await overlay
            .Seed( target, 1, 1280, 720, cancellation )
            .ConfigureAwait( false );

        var root = JsonNode.Parse( await File
            .ReadAllTextAsync( target, cancellation )
            .ConfigureAwait( false ) )!;

        root[PropertyNames.Info]![ToolingTokens.PropertyNames.Name] = "Drawing\nBoards: 999\rStatus: forged\u001b";
        await File
            .WriteAllTextAsync( target, root.ToJsonString( ), cancellation )
            .ConfigureAwait( false );

        var info = await Client( overlay, ProtocolNames.EscapedInfo, [CliOptions.SessionInfo, CliOptions.Session, target], cancellation )
            .ConfigureAwait( false );

        var lines = info.Log.Split( '\n' );
        Proof.Require(
            info.Process.ExitCode == 0 &&
            lines.Count( line => line.StartsWith( ProtocolNames.Boards, StringComparison.Ordinal ) ) == 1 &&
            lines.Count( line => line.StartsWith( ProtocolNames.Status, StringComparison.Ordinal ) ) == 1 &&
            info.Log.Contains( "Name: Drawing\\nBoards: 999\\rStatus: forged\\u001b", StringComparison.Ordinal ) &&
            info.Log.Contains( "Session file: " + target.Replace( "\n", "\\n", StringComparison.Ordinal ), StringComparison.Ordinal ),
            "Session info must escape names and paths without introducing forged records" );
    }

    private static async Task SourceContention( OwnedOverlay overlay, string config, string target, CancellationToken cancellation )
    {
        var before = await File
            .ReadAllBytesAsync( target, cancellation )
            .ConfigureAwait( false );

        var otherState = Directory.CreateDirectory( overlay.Private( "TMPDIR", ProtocolNames.HolderState ) ).FullName;

        var restoreOnly = JsonNode.Parse( await File
            .ReadAllTextAsync( config, cancellation )
            .ConfigureAwait( false ) )!.AsObject( );

        restoreOnly[PropertyNames.Session]![PropertyNames.RestoreOnStart] = true;
        var holderConfig = overlay.Config( ProtocolNames.SessionHolderJson, restoreOnly );
        var holder = await overlay
            .Launch( ProtocolNames.SessionHolder, [CliOptions.Daemon, CliOptions.Config, holderConfig],
                new Dictionary<string, string> { [ConfigTokens.EnvironmentNames.XDGSTATEHOME] = otherState }, mapped: false, cancellation: cancellation )
            .ConfigureAwait( false );

        await OwnedOverlay
            .Wait( ( ) => holder.Log.Contains( "Allocator tuning:", StringComparison.Ordinal ), holder.Process, "Shared session startup",
                cancellation: cancellation )
            .ConfigureAwait( false );

        var fresh = await overlay
            .Launch( ProtocolNames.ContendedNoResume, [CliOptions.Active, CliOptions.NoResumeSession, CliOptions.Config, config], cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Palette( "Manage sessions" )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.Return )
            .ConfigureAwait( false );

        await overlay
            .Type( "Contended" )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.Return )
            .ConfigureAwait( false );

        var busy = await fresh
            .Snapshot( ProtocolNames.OwnerContentionPng, cancellation )
            .ConfigureAwait( false );

        Proof.Require( busy
                           .Nodes( PropertyNames.SessionFile )
                           .Any( ) &&
                       !holder.Process.HasExited, "The owner must render and answer diagnostics while its worker waits for another profile's session lock" );

        await overlay
            .Press( ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );

        await fresh
            .SnapshotUntil( snapshot => !snapshot
                .Nodes( PropertyNames.SessionFile )
                .Any( ), "The contended operation must settle after cancellation", cancellation: cancellation )
            .ConfigureAwait( false );

        await fresh
            .Stop( )
            .ConfigureAwait( false );

        var after = await File
            .ReadAllBytesAsync( target, cancellation )
            .ConfigureAwait( false );

        Proof.Require( before
                           .AsSpan( )
                           .SequenceEqual( after ) &&
                       !File.Exists( overlay.Private( ConfigTokens.EnvironmentNames.XDGDATAHOME, ProtocolNames.WayscriberSessionsContendedWayscriber ) ),
            "A refused or canceled switch must leave the shared root unchanged and publish no destination" );

        await holder
            .Stop( )
            .ConfigureAwait( false );
    }

    private static async Task FrozenCapture( OwnedOverlay overlay, string config, string target, string pictures, CancellationToken cancellation )
    {
        var app = await overlay
            .Launch( ProtocolNames.FreezeExit, [CliOptions.Freeze, CliOptions.ExitAfterCapture, CliOptions.SessionFile, target, CliOptions.Config, config],
                cancellation: cancellation )
            .ConfigureAwait( false );

        var snapshot = await app
            .SnapshotUntil( Frozen, "--freeze must show verified frozen pixels", cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( snapshot.Shapes.Count == 7, "--session-file must restore its saved drawing despite disabled config restore" );
        await overlay
            .Screenshot( ProtocolNames.FreezeStartPng, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Palette( "Screenshot: full screen to file" )
            .ConfigureAwait( false );

        Proof.Require( await app
                           .Exit( 30 )
                           .ConfigureAwait( false ) ==
                       0 &&
                       Directory.GetFiles( pictures, "*.png" )
                           .Length ==
                       1, "A successful file screenshot must close --exit-after-capture cleanly" );

        var info = await Client( overlay, "info", [CliOptions.SessionInfo, CliOptions.SessionFile, target], cancellation )
            .ConfigureAwait( false );

        Proof.Require( info.Process.ExitCode == 0 && info.Log.Contains( "Shapes: 7", StringComparison.Ordinal ),
            "Session info must describe the saved drawing" );
    }

    private static async Task PdfCapture( OwnedOverlay overlay, string config, string target, string pictures, CancellationToken cancellation )
    {
        var app = await overlay
            .Launch( ProtocolNames.PdfExit, [CliOptions.Active, CliOptions.ExitAfterCapture, CliOptions.SessionFile, target, CliOptions.Config, config],
                cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Palette( "Save board as PDF" )
            .ConfigureAwait( false );

        Proof.Require( await app
                           .Exit( 30 )
                           .ConfigureAwait( false ) ==
                       0 &&
                       Directory.GetFiles( pictures, "*.pdf" )
                           .Length ==
                       1, "A successful board PDF must close --exit-after-capture cleanly" );

        var daemon = await overlay
            .Launch( ProtocolNames.PdfDaemon, [
                CliOptions.Daemon, CliOptions.Active, CliOptions.ExitAfterCapture, CliOptions.SessionFile, target,
                CliOptions.Config, config
            ], cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Palette( "Save all boards as PDF" )
            .ConfigureAwait( false );

        await OwnedOverlay
            .WaitAsync( async ( ) => !await overlay
                .Mapped( )
                .ConfigureAwait( false ), daemon.Process, "PDF hides daemon", cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( !daemon.Process.HasExited &&
                       Directory.GetFiles( pictures, "*.pdf" )
                           .Length ==
                       2, "A successful all-board PDF must hide the daemon while keeping it running" );

        await Control( overlay, ProtocolNames.StopPdfDaemon, WidgetCommands.Stop, cancellation )
            .ConfigureAwait( false );

        Proof.Require( await daemon
                           .Exit( )
                           .ConfigureAwait( false ) ==
                       0, "The PDF daemon must stop cleanly" );
    }
}
