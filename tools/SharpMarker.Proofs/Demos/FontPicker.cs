using System.Text.Json.Nodes;
using SharpMarker.Config;
using SharpMarker.Tooling;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>Choose and cycle text families on the owned output, undo the change and reopen the same session.</summary>
internal static class FontPicker
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, ProtocolNames.FontPicker,
        "Search font previews, apply, cycle, undo and restore text families.", [ProofOptions.AppOption], [], [], Run );

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, 1280, 800, cancellation: cancellation )
            .ConfigureAwait( false );

        var config = overlay.Config( ProtocolNames.FontsJson,
            new JsonObject
            {
                [PropertyNames.Overlay] = new JsonObject { [PropertyNames.DefaultMode] = "whiteboard" },
                [PropertyNames.Drawing] = new JsonObject { [PropertyNames.FontCycle] = new JsonArray( FontNames.Sans, "Monospace", "Serif" ) },
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = true },
                [ConfigTokens.PropertyNames.Keybindings] = new JsonObject { [CommandIds.StyleCycleFontFamilyPrevious] = new JsonArray( "Ctrl+Alt+J" ) }
            } );

        string[] arguments =
        [
            CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config, CliOptions.Session,
            overlay.Private( ConfigTokens.EnvironmentNames.XDGSTATEHOME, ProtocolNames.FontsWayscriber )
        ];

        await RejectFailedCatalogue( overlay, arguments, cancellation )
            .ConfigureAwait( false );

        var app = await overlay
            .Launch( "fonts", arguments, cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Type( "t" )
            .ConfigureAwait( false );

        var toolbar = await app
            .SnapshotUntil( snapshot => snapshot
                .Nodes( PropertyNames.ToolbarFontFamily )
                .Any( ), "Text family button", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Click( toolbar
                .Nodes( PropertyNames.ToolbarFontFamily )
                .Single( ), cancellation: cancellation )
            .ConfigureAwait( false );

        var catalogue = await app
            .SnapshotUntil( snapshot => CatalogueFamily( snapshot.Ui ) is not null, "A successfully enumerated catalogue with a concrete installed family",
                cancellation: cancellation )
            .ConfigureAwait( false );

        var installed = CatalogueFamily( catalogue.Ui )!;
        await overlay
            .Type( installed )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => CatalogueFamily( snapshot.Ui ) == installed, "The installed family's searchable preview", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( ProtocolNames.InstalledPng )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.U, "ctrl" )
            .ConfigureAwait( false );

        await overlay
            .Type( "Monospace" )
            .ConfigureAwait( false );

        await app
            .SnapshotUntil( snapshot => snapshot
                .Nodes( PropertyNames.FontsRow )
                .Any( node => Label( node ) == TokenNames.Monospace ), "Monospace preview", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( ProtocolNames.SearchPng )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.Return )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 300 300\ndown\nup", cancellation )
            .ConfigureAwait( false );

        await overlay
            .Type( "Font picker preview" )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.Return )
            .ConfigureAwait( false );

        await ExpectFamily( app, FontNames.Monospace, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Type( "v" )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.A, "ctrl" )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.T, "shift" )
            .ConfigureAwait( false );

        await ExpectFamily( app, FontNames.Serif, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.J, "ctrl", "alt" )
            .ConfigureAwait( false );

        await ExpectFamily( app, FontNames.Monospace, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.Z, "ctrl" )
            .ConfigureAwait( false );

        await ExpectFamily( app, FontNames.Serif, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.Z, "ctrl", "shift" )
            .ConfigureAwait( false );

        await ExpectFamily( app, FontNames.Monospace, cancellation )
            .ConfigureAwait( false );

        var selected = await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Click( selected
                .Nodes( PropertyNames.ToolbarFontFamily )
                .Single( ), cancellation: cancellation )
            .ConfigureAwait( false );

        var recent = await app
            .SnapshotUntil( snapshot => snapshot
                                            .Nodes( PropertyNames.FontsRow )
                                            .FirstOrDefault( ) is { } row &&
                                        Label( row ) == TokenNames.Monospace, "Most recent family first", cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( recent.Shapes.Count == 1, "Opening the picker must keep selected text" );
        await overlay
            .Screenshot( ProtocolNames.RecentPng )
            .ConfigureAwait( false );

        await overlay
            .Type( "Sans" )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.End )
            .ConfigureAwait( false );

        var filtered = await app
            .SnapshotUntil( snapshot => snapshot
                .Nodes( PropertyNames.FontsRow )
                .Any( node => Label( node ) == FontNames.Sans ), "Sans generic preview", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Click( filtered
                .Nodes( PropertyNames.FontsRow )
                .Single( node => Label( node ) == FontNames.Sans ), cancellation: cancellation )
            .ConfigureAwait( false );

        var changed = await ExpectFamily( app, FontNames.Sans, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.Z, "ctrl" )
            .ConfigureAwait( false );

        await ExpectFamily( app, FontNames.Monospace, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.Z, "ctrl", "shift" )
            .ConfigureAwait( false );

        await ExpectFamily( app, FontNames.Sans, cancellation )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( ProtocolNames.AppliedPng )
            .ConfigureAwait( false );

        await app
            .Stop( )
            .ConfigureAwait( false );

        var restored = await overlay
            .Launch( ProtocolNames.FontsRestored, arguments, cancellation: cancellation )
            .ConfigureAwait( false );

        var reopened = await ExpectFamily( restored, FontNames.Sans, cancellation )
            .ConfigureAwait( false );

        Proof.Require( SceneRecords.Same( reopened
            .Shapes[0][PropertyNames.Id], changed
            .Shapes[0][PropertyNames.Id] ), "Restart keeps the text identity" );

        await overlay
            .Screenshot( ProtocolNames.RestoredPng )
            .ConfigureAwait( false );

        await restored
            .Stop( )
            .ConfigureAwait( false );

        return new JsonObject
        {
            [ProtocolNames.CatalogueLoaded] = true,
            [ProtocolNames.InstalledFamily] = installed,
            [ProtocolNames.EnumerationFailureRejected] = true,
            [ProtocolNames.SearchPreview] = true,
            [ProtocolNames.ToolbarPicker] = true,
            [ProtocolNames.RecentFirst] = true,
            [ProtocolNames.PointerApply] = true,
            [ProtocolNames.NextAndPrevious] = true,
            [ProtocolNames.SingleStepUndoRedo] = true,
            [ProtocolNames.SessionRestart] = true
        };
    }

    private static Task<AppSnapshot> ExpectFamily( OverlayApp app, string family, CancellationToken cancellation ) => app.SnapshotUntil( snapshot =>
        snapshot.Shapes.Count == 1 &&
        snapshot
            .Shapes[0][PropertyNames.TextStyle]?[PropertyNames.Family]
            ?.GetValue<string>( ) ==
        family, "Text family " + family, cancellation: cancellation );

    private static string Label( JsonObject node ) => node[PropertyNames.Label]
                                                          ?.GetValue<string>( ) ??
                                                      "";

    internal static string? CatalogueFamily( JsonArray ui )
    {
        var nodes = ui
            .OfType<JsonObject>( )
            .ToArray( );

        if ( !nodes.Any( node => node[PropertyNames.Key]
                                     ?.GetValue<string>( ) ==
                                 ProtocolNames.FontsHint &&
                                 Label( node ) == TokenNames.ChooseTabMonospaceEnterApplyEscCancel ) )
        {
            return null;
        }

        return nodes
            .Where( node => node[PropertyNames.Key]
                                ?.GetValue<string>( ) ==
                            ProtocolNames.FontsRow )
            .Select( Label )
            .FirstOrDefault( family =>
                family.Length > 0 && !new[] { FontNames.Sans, "Serif", "Monospace" }.Contains( family, StringComparer.OrdinalIgnoreCase ) );
    }

    private static async Task RejectFailedCatalogue( OwnedOverlay overlay, string[] arguments, CancellationToken cancellation )
    {
        var empty = overlay.Private( "TMPDIR", ProtocolNames.EmptyFontconfigXml );
        await File
            .WriteAllTextAsync( empty, "<?xml version=\"1.0\"?><!DOCTYPE fontconfig SYSTEM \"urn:fontconfig:fonts.dtd\"><fontconfig/>", cancellation )
            .ConfigureAwait( false );

        var isolated = arguments[..^1]
            .Append( overlay.Private( ConfigTokens.EnvironmentNames.XDGSTATEHOME, ProtocolNames.FontsUnavailableWayscriber ) );

        var app = await overlay
            .Launch( ProtocolNames.FontsUnavailable, isolated, new Dictionary<string, string> { [EnvironmentNames.FONTCONFIGFILE] = empty },
                cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Type( "t" )
            .ConfigureAwait( false );

        var toolbar = await app
            .SnapshotUntil( snapshot => snapshot
                .Nodes( PropertyNames.ToolbarFontFamily )
                .Any( ), "Text family button without fonts", cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Click( toolbar
                .Nodes( PropertyNames.ToolbarFontFamily )
                .Single( ), cancellation: cancellation )
            .ConfigureAwait( false );

        var failed = await app
            .SnapshotUntil( snapshot => snapshot
                    .Nodes( PropertyNames.FontsHint )
                    .Any( node => Label( node ) == TokenNames.NoInstalledFontsWereFoundUsingGenericFontFallbacks ),
                "Forced empty enumeration reports fallback-only catalogue", cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( failed
            .Nodes( PropertyNames.FontsRow )
            .Any( node => Label( node ) == TokenNames.Monospace ), "Failure retains generic fallback rows" );

        Proof.Require( CatalogueFamily( failed.Ui ) is null, "Fallback-only enumeration must not certify catalogue loading" );
        await app
            .Snapshot( ProtocolNames.FailedCataloguePng, cancellation )
            .ConfigureAwait( false );

        await app
            .Stop( )
            .ConfigureAwait( false );
    }
}
