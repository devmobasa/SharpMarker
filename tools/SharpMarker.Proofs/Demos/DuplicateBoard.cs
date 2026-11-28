using System.Text.Json.Nodes;
using SharpMarker.Config;
using SharpMarker.Tooling;
using SkiaSharp;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

internal static class DuplicateBoard
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, ProtocolNames.DuplicateBoard,
        "Duplicate a two-page board, compare its pixels and reopen the saved copy.", [ProofOptions.AppOption], [], [], Run );

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, 1280, 800, cancellation: cancellation )
            .ConfigureAwait( false );

        var config = overlay.Config( ProtocolNames.BoardsJson,
            new JsonObject
            {
                [PropertyNames.Overlay] = new JsonObject { [PropertyNames.DefaultMode] = "whiteboard", [PropertyNames.ShowStatusBar] = false },
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = true },
                [PropertyNames.Boards] = new JsonObject
                {
                    [PropertyNames.MaxCount] = 4,
                    [ConfigTokens.PropertyNames.Templates] = new JsonArray( new JsonObject
                    {
                        [PropertyNames.Id] = "whiteboard",
                        [ToolingTokens.PropertyNames.Name] = "Teaching",
                        [PropertyNames.Color] = "#fafafa",
                        [PropertyNames.Paper] = "grid",
                        [PropertyNames.Spacing] = 32,
                        [PropertyNames.PenColor] = "#000000",
                        [PropertyNames.Pinned] = true
                    } )
                }
            } );

        var session = overlay.Private( ConfigTokens.EnvironmentNames.XDGSTATEHOME, ProtocolNames.DuplicateWayscriber );
        string[] arguments = [CliOptions.Active, CliOptions.Config, config, CliOptions.Session, session];
        var app = await overlay
            .Launch( "original", arguments, cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 200 300\ndown\nmove 310 300\nmove 420 300\nup", cancellation )
            .ConfigureAwait( false );

        await overlay
            .Palette( "New page" )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 200 400\ndown\nmove 310 450\nmove 420 500\nup", cancellation )
            .ConfigureAwait( false );

        var before = await app
            .SnapshotUntil( snapshot => snapshot.Shapes.Count == 1 &&
                                        Pages( snapshot, "whiteboard" )
                                            .Length ==
                                        2, "The original two-page board", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Palette( "Duplicate board" )
            .ConfigureAwait( false );

        var copy = await app
            .SnapshotUntil( snapshot => ActiveBoard( snapshot )[ToolingTokens.PropertyNames.Name]
                                            ?.GetValue<string>( ) ==
                                        TokenNames.TeachingCopy, "The duplicated board", cancellation: cancellation )
            .ConfigureAwait( false );

        var board = ActiveBoard( copy );
        var id = board[PropertyNames.Id]!.GetValue<string>( );
        var pages = Pages( copy, id );
        Proof.Require( copy.Document[PropertyNames.Boards]!.AsArray( )
                           .Count ==
                       4 &&
                       pages.Length == 2, "The copy must contain both pages" );

        var source = before.Document[PropertyNames.Boards]!
            .AsArray( )
            .OfType<JsonObject>( )
            .Single( item => item[PropertyNames.Id]!.GetValue<string>( ) == TokenNames.Whiteboard );

        foreach ( var key in new[] { "look", "pen", "pinned", "persist" } )
        {
            Proof.Require( JsonNode.DeepEquals( source[key], board[key] ), "The copy must preserve " + key );
        }

        var originals = Pages( before, "whiteboard" )
            .SelectMany( page => page[ToolingTokens.PropertyNames.Shapes]!
                .AsArray( )
                .OfType<JsonObject>( ) )
            .Select( shape => shape[PropertyNames.Id]!.GetValue<string>( ) )
            .ToHashSet( StringComparer.Ordinal );

        Proof.Require( pages
            .SelectMany( page => page[ToolingTokens.PropertyNames.Shapes]!
                .AsArray( )
                .OfType<JsonObject>( ) )
            .All( shape => !originals.Contains( shape[PropertyNames.Id]!.GetValue<string>( ) ) ), "Every copied shape needs its own identity" );

        using ( var originalPixels = Png.Load( before.Image ) )
        {
            using var copiedPixels = Png.Load( copy.Image );
            Proof.Require( Png.Difference( originalPixels, copiedPixels, new SKRectI( 100, 150, 1100, 700 ) )
                               .Maximum ==
                           0, "The copied page's paper and ink must match the original's pixels" );
        }

        await overlay
            .Screenshot( ProtocolNames.CopyPng )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.F3 )
            .ConfigureAwait( false );

        await overlay
            .Press( ConfigTokens.PropertyNames.Tab )
            .ConfigureAwait( false );

        await overlay
            .Press( ConfigTokens.PropertyNames.Menu )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot
                .Ui.OfType<JsonObject>( )
                .Any( node => node[PropertyNames.Label]
                                  ?.GetValue<string>( ) ==
                              TokenNames.DuplicateBoard ), "The board menu's duplicate command at the board limit", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( ProtocolNames.BoardMenuPng )
            .ConfigureAwait( false );

        await overlay
            .Press( ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );

        await overlay
            .Press( ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );

        await app
            .Stop( HarnessSignal.Terminate )
            .ConfigureAwait( false );

        Proof.Require( File.Exists( session ), "The private session must be saved" );
        var restarted = await overlay
            .Launch( "restored", arguments, cancellation: cancellation )
            .ConfigureAwait( false );

        var restored = await restarted
            .SnapshotUntil( snapshot => ActiveBoard( snapshot )[PropertyNames.Id]
                                            ?.GetValue<string>( ) ==
                                        id, "The saved board copy after restart", cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( Pages( restored, id )
            .Select( page => page[PropertyNames.Id]!.GetValue<string>( ) )
            .SequenceEqual( pages.Select( page => page[PropertyNames.Id]!.GetValue<string>( ) ) ), "The copied pages must survive restart unchanged" );

        await overlay
            .Screenshot( ProtocolNames.RestoredPng )
            .ConfigureAwait( false );

        var text = await ExistingText( overlay, restarted, cancellation )
            .ConfigureAwait( false );

        await TypingLimit( overlay, text, cancellation )
            .ConfigureAwait( false );

        return new JsonObject
        {
            [ProtocolNames.PagesCopied] = 2,
            [ProtocolNames.MetadataRetained] = true,
            [ProtocolNames.IndependentShapeIds] = true,
            [ProtocolNames.CanvasPixelsIdentical] = true,
            [ProtocolNames.BoardMenuVisible] = true,
            [ProtocolNames.SavedAndReopened] = true,
            [ProtocolNames.ExistingTextCommittedBeforeCopy] = true,
            [ProtocolNames.TypingLimitNoticePainted] = true,
            [ProtocolNames.TypingLimitKeepsDraft] = true
        };
    }

    private static async Task<OverlayApp> ExistingText( OwnedOverlay overlay, OverlayApp previous, CancellationToken cancellation )
    {
        await previous
            .Stop( HarnessSignal.Terminate )
            .ConfigureAwait( false );

        var config = overlay.Config( ProtocolNames.EditedTextJson,
            new JsonObject
            {
                [PropertyNames.Overlay] = new JsonObject { [PropertyNames.DefaultMode] = "whiteboard" },
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false },
                [ConfigTokens.PropertyNames.Keybindings] = new JsonObject { [CommandIds.BoardsDuplicateBoard] = new JsonArray( "Ctrl+Alt+D" ) }
            } );

        var app = await overlay
            .Launch( ProtocolNames.EditedText, [CliOptions.Active, CliOptions.Config, config], cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Type( "t" )
            .ConfigureAwait( false );

        await overlay
            .Point( "click 300 300", cancellation )
            .ConfigureAwait( false );

        await overlay
            .Type( "Original" )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.Return )
            .ConfigureAwait( false );

        await overlay
            .Palette( "Select tool" )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.A, "ctrl" )
            .ConfigureAwait( false );

        await overlay
            .Palette( "Edit selected text" )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.End, "ctrl" )
            .ConfigureAwait( false );

        await overlay
            .Type( " edited" )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.D, "ctrl", "alt" )
            .ConfigureAwait( false );

        var copy = await app
            .SnapshotUntil( snapshot => ActiveBoard( snapshot )[ToolingTokens.PropertyNames.Name]
                                            ?.GetValue<string>( ) ==
                                        TokenNames.WhiteboardCopy, "Duplicating while editing existing text", cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( copy
                           .Shapes.Single( )[PropertyNames.Text]
                           ?.GetValue<string>( ) ==
                       TokenNames.OriginalEdited, "The copy must keep the text edit" );

        var source = Pages( copy, "whiteboard" )
            .Single( )[ToolingTokens.PropertyNames.Shapes]!
            .AsArray( )
            .Single( )!;

        var geometry = source[ToolingTokens.PropertyNames.Geometry]!.GetValue<string>( );
        Proof.Require( copy.Session[ToolingTokens.PropertyNames.GeometryPool]![geometry]![PropertyNames.Text]
                           ?.GetValue<string>( ) ==
                       TokenNames.OriginalEdited, "The source must also keep the text edit" );

        await overlay
            .Screenshot( ProtocolNames.EditedTextPng )
            .ConfigureAwait( false );

        return app;
    }

    private static async Task TypingLimit( OwnedOverlay overlay, OverlayApp previous, CancellationToken cancellation )
    {
        await previous
            .Stop( HarnessSignal.Terminate )
            .ConfigureAwait( false );

        var config = overlay.Config( ProtocolNames.TypingLimitJson,
            new JsonObject
            {
                [PropertyNames.Overlay] = new JsonObject { [PropertyNames.DefaultMode] = "whiteboard" },
                [PropertyNames.Boards] = new JsonObject { [PropertyNames.MaxCount] = 3 },
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false },
                [ConfigTokens.PropertyNames.Keybindings] = new JsonObject { [CommandIds.BoardsDuplicateBoard] = new JsonArray( "Ctrl+Alt+J" ) }
            } );

        var app = await overlay
            .Launch( ProtocolNames.TypingLimit, [CliOptions.Active, CliOptions.Config, config], cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Type( "t" )
            .ConfigureAwait( false );

        await overlay
            .Point( "click 300 300", cancellation )
            .ConfigureAwait( false );

        await overlay
            .Type( "Still typing" )
            .ConfigureAwait( false );

        var before = await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.J, "ctrl", "alt" )
            .ConfigureAwait( false );

        var refused = await app
            .Snapshot( ProtocolNames.TypingLimitNoticePng, cancellation )
            .ConfigureAwait( false );

        Proof.Require( refused.Document[PropertyNames.Boards]!.AsArray( )
                           .Count ==
                       3 &&
                       refused.Shapes.Count == 0 &&
                       refused
                           .Ui.OfType<JsonObject>( )
                           .Any( node => node[PropertyNames.Kind]
                                             ?.GetValue<string>( ) ==
                                         TokenNames.TextCaretVisual ), "A board-limit shortcut must leave the text draft and document alone" );

        using ( var oldPixels = Png.Load( before.Image ) )
        {
            using var refusedPixels = Png.Load( refused.Image );
            Proof.Require( Png.Difference( oldPixels, refusedPixels, new SKRectI( 0, 744, 1280, 800 ) )
                               .Maximum >
                           0, "A board-limit shortcut while typing must paint its refusal in the status band" );
        }

        await overlay
            .Type( " safely" )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.Return )
            .ConfigureAwait( false );

        var committed = await app
            .SnapshotUntil( snapshot => snapshot.Shapes.Count == 1, "Finishing the refused draft", cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( committed
                           .Shapes.Single( )[PropertyNames.Text]
                           ?.GetValue<string>( ) ==
                       TokenNames.StillTypingSafely &&
                       committed.Document[PropertyNames.Boards]!.AsArray( )
                           .Count ==
                       3, "Typing must continue after the refused shortcut" );
    }

    private static JsonObject ActiveBoard( AppSnapshot snapshot ) => snapshot.Document[PropertyNames.Boards]!
        .AsArray( )
        .OfType<JsonObject>( )
        .Single( board => board[PropertyNames.Id]!.GetValue<string>( ) == snapshot.ActiveScene[PropertyNames.Board]!.GetValue<string>( ) );

    private static JsonObject[] Pages( AppSnapshot snapshot, string board ) => snapshot.Document[ToolingTokens.PropertyNames.Scenes]!
        .AsArray( )
        .OfType<JsonObject>( )
        .Where( page => page[PropertyNames.Board]!.GetValue<string>( ) == board )
        .ToArray( );
}
