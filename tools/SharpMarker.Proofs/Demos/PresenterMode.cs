using System.Text.Json.Nodes;
using SharpMarker.Tooling;
using SkiaSharp;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>
/// Presenter and Focus mode on a whiteboard. Ctrl+Shift+M hides the toolbar and the status line, and pressed again brings them back as they
/// were; Focus mode from the palette hides them too, and Shift+F9 brings them back. The compositor's screenshots show what the overlay committed:
/// while a mode is on, the toolbar's and the zoom pill's areas are bare board, and the status line shows only the notice.
/// </summary>
internal static class PresenterMode
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, LocalNames.PresenterMode, "Hide and restore the chrome with Presenter and Focus mode.",
        [ProofOptions.AppOption], [], [], Run );

    /// <summary>The whiteboard's colour.</summary>
    private static readonly SKColor Board = new( 248, 249, 252 );

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, 1280, 800, cancellation: cancellation )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 2 400", cancellation )
            .ConfigureAwait( false );

        var config = overlay.Config( LocalNames.PresenterJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Overlay] = new JsonObject { [PropertyNames.DefaultMode] = "whiteboard" },
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false }
            } );

        var app = await overlay
            .Launch( "app", [CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config], cancellation: cancellation )
            .ConfigureAwait( false );

        async Task<AppSnapshot> Until( Func<AppSnapshot, bool> condition, string what ) =>
            await app
                .SnapshotUntil( condition, what, cancellation: cancellation )
                .ConfigureAwait( false );

        var shown = await Until( snapshot => Chrome( snapshot ) is { Toolbar: not null, Status: not null }, "The toolbar and the status line" )
            .ConfigureAwait( false );

        var (toolbar, status) = Chrome( shown );
        var pill = Bounds( shown, key => key.StartsWith( ProtocolNames.ZoomPill, StringComparison.Ordinal ) ) ??
                   throw new ProofFailure( "The zoom pill must show beside the status line at 100%" );

        using var before = Png.Load( await overlay
            .Screenshot( LocalNames.ChromePng )
            .ConfigureAwait( false ) );

        Proof.Require( Png.CountNotColor( before, toolbar!.Value, Board ) > 0 && Png.CountNotColor( before, status!.Value, Board ) > 0,
            "The toolbar and the status line must be drawn before a mode hides them" );

        await overlay
            .Chord( PropertyNames.M, "ctrl", "shift" )
            .ConfigureAwait( false );

        await Until( snapshot => Mode( snapshot ) == TokenNames.Presenter && Chrome( snapshot ) is { Toolbar: null, Status: null },
                "Presenter mode hiding the toolbar and the status segments" )
            .ConfigureAwait( false );

        // The notice shows alone at the left of the status band; the toolbar's area and the zoom pill's must be bare board.
        await Task
            .Delay( 300, cancellation )
            .ConfigureAwait( false );

        using var hidden = Png.Load( await overlay
            .Screenshot( ProtocolNames.PresenterPng )
            .ConfigureAwait( false ) );

        var toolbarLeft = Png.CountNotColor( hidden, toolbar.Value, Board );
        Proof.Require( toolbarLeft == 0, "Presenter mode must leave the toolbar's area bare board, found " + toolbarLeft + " marked pixels" );
        Proof.Require( Png.CountNotColor( before, pill, Board ) > 0 && Png.CountNotColor( hidden, pill, Board ) == 0,
            "Presenter mode must leave the zoom pill's area bare board" );

        await overlay
            .Chord( PropertyNames.M, "ctrl", "shift" )
            .ConfigureAwait( false );

        var restored = await Until( snapshot => Mode( snapshot ) == TokenNames.None && Chrome( snapshot ) is { Toolbar: not null, Status: not null },
                "Leaving Presenter mode bringing the toolbar and the status line back" )
            .ConfigureAwait( false );

        Proof.Require( Chrome( restored )
                           .Toolbar ==
                       toolbar, "The toolbar must come back where it was" );

        await Task
            .Delay( 300, cancellation )
            .ConfigureAwait( false );

        using var after = Png.Load( await overlay
            .Screenshot( LocalNames.PresenterOffPng )
            .ConfigureAwait( false ) );

        Proof.Require( Same( before, after, toolbar.Value ), "The toolbar must come back exactly as it was drawn" );

        await overlay
            .Palette( "Focus mode" )
            .ConfigureAwait( false );

        await Until( snapshot => Mode( snapshot ) == LocalNames.Focus && Chrome( snapshot ) is { Toolbar: null, Status: null },
                "Focus mode hiding the toolbar and the status segments" )
            .ConfigureAwait( false );

        await Task
            .Delay( 300, cancellation )
            .ConfigureAwait( false );

        using var focused = Png.Load( await overlay
            .Screenshot( LocalNames.FocusPng )
            .ConfigureAwait( false ) );

        Proof.Require( Png.CountNotColor( focused, toolbar.Value, Board ) == 0, "Focus mode must leave the toolbar's area bare board" );

        await overlay
            .Chord( PropertyNames.F9, "shift" )
            .ConfigureAwait( false );

        await Until( snapshot => Mode( snapshot ) == TokenNames.None && Chrome( snapshot ) is { Toolbar: not null, Status: not null },
                "Shift+F9 leaving Focus mode with the toolbar and the status line back" )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( LocalNames.FocusOffPng )
            .ConfigureAwait( false );

        var final = await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        Proof.Require( final.Shapes.Count == 0, "Neither mode may draw, found " + final.Shapes.Count + " shapes" );

        return new JsonObject
        {
            [LocalNames.PresenterHidesToolbarAndStatus] = true,
            [LocalNames.PresenterToolbarAreaBare] = true,
            [LocalNames.PresenterZoomPillAreaBare] = true,
            [LocalNames.PresenterOffRestoresToolbarPixels] = true,
            [LocalNames.FocusHidesToolbarAndStatus] = true,
            [LocalNames.ShiftF9LeavesFocus] = true,
            [ProtocolNames.NoShapeDrawn] = true
        };
    }

    private static string? Mode( AppSnapshot snapshot ) => snapshot
        .State[PropertyNames.ChromeMode]
        ?.GetValue<string>( );

    /// <summary>The bounds the toolbar's widgets and the status line's segments cover, or null for one that shows none.</summary>
    private static (SKRectI? Toolbar, SKRectI? Status) Chrome( AppSnapshot snapshot ) =>
        (Bounds( snapshot, key => key.StartsWith( ProtocolNames.Toolbar, StringComparison.Ordinal ) ),
            Bounds( snapshot, key => key.StartsWith( LocalNames.StatusPart, StringComparison.Ordinal ) ));

    private static SKRectI? Bounds( AppSnapshot snapshot, Func<string, bool> match )
    {
        var nodes = snapshot
            .Ui.OfType<JsonObject>( )
            .Where( node => node[PropertyNames.Key]
                                ?.GetValue<string>( ) is { } key &&
                            match( key ) )
            .ToArray( );

        return nodes.Length == 0
            ? null
            : new SKRectI( ( int ) nodes.Min( node => node[PropertyNames.Left]!.GetValue<float>( ) ),
                ( int ) nodes.Min( node => node[PropertyNames.Top]!.GetValue<float>( ) ),
                ( int ) MathF.Ceiling( nodes.Max( node => node[PropertyNames.Right]!.GetValue<float>( ) ) ),
                ( int ) MathF.Ceiling( nodes.Max( node => node[PropertyNames.Bottom]!.GetValue<float>( ) ) ) );
    }

    private static bool Same( SKBitmap first, SKBitmap second, SKRectI area )
    {
        for ( var y = Math.Max( 0, area.Top ); y < Math.Min( first.Height, area.Bottom ); y++ )
        {
            for ( var x = Math.Max( 0, area.Left ); x < Math.Min( first.Width, area.Right ); x++ )
            {
                if ( first.GetPixel( x, y ) != second.GetPixel( x, y ) )
                {
                    return false;
                }
            }
        }

        return true;
    }
}

file static class LocalNames
{
    internal const string ChromePng = "chrome.png";

    internal const string Focus = "Focus";

    internal const string FocusHidesToolbarAndStatus = "focus_hides_toolbar_and_status";

    internal const string FocusOffPng = "focus-off.png";

    internal const string FocusPng = "focus.png";

    internal const string PresenterHidesToolbarAndStatus = "presenter_hides_toolbar_and_status";

    internal const string PresenterJson = "presenter.json";

    internal const string PresenterMode = "presenter-mode";

    internal const string PresenterOffPng = "presenter-off.png";

    internal const string PresenterOffRestoresToolbarPixels = "presenter_off_restores_toolbar_pixels";

    internal const string PresenterToolbarAreaBare = "presenter_toolbar_area_bare";

    internal const string PresenterZoomPillAreaBare = "presenter_zoom_pill_area_bare";

    internal const string ShiftF9LeavesFocus = "shift_f9_leaves_focus";

    internal const string StatusPart = "status-part:";
}
