using System.Text.Json.Nodes;
using SharpMarker.Tooling;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>Edits text in the middle, replaces a selection, re-edits the same object and commits Unicode through a real fcitx.</summary>
internal static class Phase9Text
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, LocalNames.Phase9Text, "Exercise full text editing and real fcitx Unicode input.",
        [ProofOptions.AppOption], [], [], Run );

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, 1280, 720, cancellation: cancellation )
            .ConfigureAwait( false );

        var config = overlay.Config( LocalNames.TextJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Overlay] = new JsonObject { [PropertyNames.DefaultMode] = "whiteboard" },
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = true, [ToolingTokens.PropertyNames.AutosaveSeconds] = 60 }
            } );

        string[] arguments =
        [
            CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config, CliOptions.Session,
            overlay.Private( ConfigTokens.EnvironmentNames.XDGSTATEHOME, LocalNames.TextWayscriber )
        ];

        var app = await overlay
            .Launch( "text", arguments, cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Type( "t" )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 300 300\ndown\nup", cancellation )
            .ConfigureAwait( false );

        await overlay
            .Type( "ABCDE" )
            .ConfigureAwait( false );

        await overlay
            .Key( CliOptions.K, "Left", CliOptions.K, "Left" )
            .ConfigureAwait( false );

        await overlay
            .Type( "X" )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.Left, "shift" )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( LocalNames.SelectionPng )
            .ConfigureAwait( false );

        await overlay
            .Type( "Y" )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.Return )
            .ConfigureAwait( false );

        var first = (await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false )).Shapes;

        Proof.Require( Text( first[0] ) == LocalNames.ABCYDE, "Typing in the middle and over a selection must give ABCYDE, found " + Text( first[0] ) );

        // V re-enters the selected text; Home moves to its start.
        await overlay
            .Type( "v" )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.A, "ctrl" )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.Return )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.Home )
            .ConfigureAwait( false );

        await overlay
            .Type( "Edited " )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.Return )
            .ConfigureAwait( false );

        var edited = (await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false )).Shapes;

        Proof.Require( Phase9Scene.Same( edited[0][PropertyNames.Id], first[0][PropertyNames.Id] ) && Text( edited[0] ) == LocalNames.EditedABCYDE,
            "Editing must keep the object's id and give 'Edited ABCYDE', found " + Text( edited[0] ) );

        await overlay
            .Screenshot( LocalNames.EditedPng )
            .ConfigureAwait( false );

        var fcitx = await Fcitx( overlay, app, cancellation )
            .ConfigureAwait( false );

        var original = (await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false )).Shapes;

        await app
            .Stop( HarnessSignal.Terminate )
            .ConfigureAwait( false );

        var restored = await overlay
            .Launch( LocalNames.TextRestored, arguments, cancellation: cancellation )
            .ConfigureAwait( false );

        var again = (await restored
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false )).Shapes;

        Proof.Require( again
            .Select( shape => shape.ToJsonString( ) )
            .SequenceEqual( original.Select( shape => shape.ToJsonString( ) ) ), "A restart must restore the same text objects" );

        await overlay
            .Screenshot( ProtocolNames.RestoredPng )
            .ConfigureAwait( false );

        await restored
            .Stop( HarnessSignal.Terminate )
            .ConfigureAwait( false );

        return new JsonObject
        {
            [LocalNames.MidTextInsert] = true,
            [LocalNames.SelectionReplacement] = true,
            [LocalNames.ExistingIdPreserved] = true,
            [PropertyNames.Restart] = true,
            [LocalNames.Fcitx] = fcitx
        };
    }

    /// <summary>
    /// Commits 漢 through fcitx's Unicode input when fcitx5 is installed, and reports whether it was available and passed. The input
    /// method runs on the private compositor and bus, never the owner's.
    /// </summary>
    private static async Task<JsonObject> Fcitx( OwnedOverlay overlay, OverlayApp app, CancellationToken cancellation )
    {
        var available = Installed( LocalNames.Fcitx5 );
        var result = new JsonObject { [LocalNames.Available] = available, [ToolingTokens.PropertyNames.Passed] = false };
        if ( !available )
        {
            return result;
        }

        var fcitx = overlay.Spawn(
            [LocalNames.Fcitx5, LocalNames.D, LocalNames.Disable, LocalNames.XcbXimKimpanelNotificationitem, WidgetCommands.Verbose, LocalNames.KeyTrace5],
            "fcitx" );

        await Task
            .Delay( 1000, cancellation )
            .ConfigureAwait( false );

        Proof.Require( !fcitx.HasExited, "fcitx exited: see fcitx.trace" );
        await overlay
            .Type( "t" )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 300 400\ndown\nup", cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.U, "ctrl", "shift" )
            .ConfigureAwait( false );

        await overlay
            .Type( "6f22" )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( LocalNames.FcitxPreeditPng )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.Space )
            .ConfigureAwait( false );

        await Task
            .Delay( 300, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.Return )
            .ConfigureAwait( false );

        var shapes = (await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false )).Shapes;

        Proof.Require( shapes.Any( shape => Text( shape ) == LocalNames.Character6F22 ), "fcitx's Unicode input must commit 漢 as a text object" );
        result[ToolingTokens.PropertyNames.Passed] = true;
        await overlay
            .Screenshot( LocalNames.FcitxCommittedPng )
            .ConfigureAwait( false );

        overlay.Nested.SignalApplication( fcitx, HarnessSignal.Terminate );
        await fcitx
            .WaitForExitAsync( cancellation )
            .WaitAsync( TimeSpan.FromSeconds( 5 ), cancellation )
            .ConfigureAwait( false );

        return result;
    }

    private static string? Text( JsonObject shape ) => shape[PropertyNames.Text] is JsonValue value && value.TryGetValue<string>( out var text ) ? text : null;

    private static bool Installed( string program ) => (System.Environment.GetEnvironmentVariable( LocalNames.PATH ) ?? "")
        .Split( Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries )
        .Any( folder => File.Exists( Path.Combine( folder, program ) ) );
}

file static class LocalNames
{
    internal const string ABCYDE = "ABCYDE";

    internal const string Available = "available";

    internal const string Character6F22 = "漢";

    internal const string D = "-D";

    internal const string Disable = "--disable";

    internal const string EditedABCYDE = "Edited ABCYDE";

    internal const string EditedPng = "edited.png";

    internal const string ExistingIdPreserved = "existing_id_preserved";

    internal const string Fcitx = "fcitx";

    internal const string Fcitx5 = "fcitx5";

    internal const string FcitxCommittedPng = "fcitx-committed.png";

    internal const string FcitxPreeditPng = "fcitx-preedit.png";

    internal const string KeyTrace5 = "key_trace=5";

    internal const string MidTextInsert = "mid_text_insert";

    internal const string PATH = "PATH";

    internal const string Phase9Text = "phase9-text";

    internal const string SelectionPng = "selection.png";

    internal const string SelectionReplacement = "selection_replacement";

    internal const string TextJson = "text.json";

    internal const string TextRestored = "text-restored";

    internal const string TextWayscriber = "text.wayscriber";

    internal const string XcbXimKimpanelNotificationitem = "xcb,xim,kimpanel,notificationitem";
}
