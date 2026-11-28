using System.Text.Json.Nodes;
using SharpMarker.Tooling;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>Places, recolours, inspects and restores sticky notes.</summary>
internal static class StickyNotes
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, LocalNames.StickyNotes, "Place, recolour, inspect and restore sticky notes.",
        [ProofOptions.AppOption], [], [], Run );

    private static readonly string[] NoteColors = ["#C4E2FF", "#FFC8DA", "#FFF08C"];

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, 1280, 720, cancellation: cancellation )
            .ConfigureAwait( false );

        var config = overlay.Config( LocalNames.NotesJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Overlay] = new JsonObject { [PropertyNames.DefaultMode] = "whiteboard" },
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = true, [ToolingTokens.PropertyNames.AutosaveSeconds] = 60 }
            } );

        string[] arguments =
        [
            CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config, CliOptions.Session,
            overlay.Private( ConfigTokens.EnvironmentNames.XDGSTATEHOME, LocalNames.NotesWayscriber )
        ];

        async Task Place( int x, int y, string text )
        {
            await overlay
                .Point( $"warp {x} {y}\ndown\nup", cancellation )
                .ConfigureAwait( false );

            await overlay
                .Type( text )
                .ConfigureAwait( false );
        }

        var app = await overlay
            .Launch( "notes", arguments, cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Type( "n" )
            .ConfigureAwait( false );

        var tools = (await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false )).Session[PropertyNames.Tools]!;

        Proof.Require( tools[LocalNames.CurrentTool]
                           ?.GetValue<string>( ) ==
                       LocalNames.Text, "N must choose the sticky note's Text tool" );

        await Place( 170, 220, "Sticky notes keep a soft card behind dark text" )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( LocalNames.EditingPng )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.Return )
            .ConfigureAwait( false );

        await overlay
            .Palette( "note color pink" )
            .ConfigureAwait( false );

        await Place( 560, 250, "Pink: review copy" )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.Return )
            .ConfigureAwait( false );

        await overlay
            .Palette( "note color blue" )
            .ConfigureAwait( false );

        await Place( 900, 210, "Blue: ship on Friday after the demo" )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.Return )
            .ConfigureAwait( false );

        var notes = (await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false )).Shapes;

        Proof.Require( notes.Count == 3, "Three notes must be placed, found " + notes.Count );
        Proof.Require( notes.All( note => note[PropertyNames.Type]
                                              ?.GetValue<string>( ) ==
                                          TokenNames.Text &&
                                          note[LocalNames.WrapWidth]
                                              ?.GetValue<double>( ) ==
                                          220 ), "Every note must be text wrapped at 220 px" );

        var colors = notes
            .Select( note => note[PropertyNames.TextStyle]![PropertyNames.Background]!
                .GetValue<string>( )
                .ToUpperInvariant( )[..7] )
            .Order( )
            .ToArray( );

        Proof.Require( colors.SequenceEqual( NoteColors ), "The notes must be yellow, pink and blue: " + string.Join( ", ", colors ) );
        await overlay
            .Screenshot( LocalNames.NotesPng )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 600 270\ndown right\nup right", cancellation )
            .ConfigureAwait( false );

        await Task
            .Delay( 300, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( ProtocolNames.PropertiesPng )
            .ConfigureAwait( false );

        await overlay
            .Press( ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );

        var saved = await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( saved
                           .Session[ToolingTokens.PropertyNames.SchemaVersion]
                           ?.GetValue<int>( ) ==
                       1, "The session schema must stay at version 1" );

        await app
            .Stop( HarnessSignal.Terminate )
            .ConfigureAwait( false );

        var restored = await overlay
            .Launch( LocalNames.NotesRestored, arguments, cancellation: cancellation )
            .ConfigureAwait( false );

        var again = (await restored
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false )).Shapes;

        Proof.Require( again
            .Select( shape => shape.ToJsonString( ) )
            .SequenceEqual( saved.Shapes.Select( shape => shape.ToJsonString( ) ) ), "A restart must restore the same notes" );

        await restored
            .Stop( HarnessSignal.Terminate )
            .ConfigureAwait( false );

        return new JsonObject
        {
            [LocalNames.Notes] = 3,
            [LocalNames.SchemaVersion] = 1,
            [LocalNames.RestartEqual] = true,
            [LocalNames.NoteColors] = new JsonArray( [.. NoteColors.Select( color => JsonValue.Create( color ) )] )
        };
    }
}

file static class LocalNames
{
    internal const string CurrentTool = "currentTool";

    internal const string EditingPng = "editing.png";

    internal const string NoteColors = "note_colors";

    internal const string Notes = "notes";

    internal const string NotesJson = "notes.json";

    internal const string NotesPng = "notes.png";

    internal const string NotesRestored = "notes-restored";

    internal const string NotesWayscriber = "notes.wayscriber";

    internal const string RestartEqual = "restart_equal";

    internal const string SchemaVersion = "schema_version";

    internal const string StickyNotes = "sticky-notes";

    internal const string Text = "Text";

    internal const string WrapWidth = "wrapWidth";
}
