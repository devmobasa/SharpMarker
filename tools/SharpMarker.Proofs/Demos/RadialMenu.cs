using System.Text.Json.Nodes;
using SharpMarker.Tooling;
using ConfigTokens = global::SharpMarker.Config;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Demos;

/// <summary>
/// The radial menu, Undo all and Redo all, and moving a board, on a whiteboard with one stroke. A middle click opens the menu, a
/// group opens on hover and its tool picks on a click, a held middle press flicked towards a tool picks it, a colour applies, the
/// wheel and the gauge change the size, and the status bar's tool opens the menu too. Space+drag moves the board, its status
/// segment puts it back, and Undo all and Redo all take back and bring back every step. None of the menu's clicks draws.
/// </summary>
internal static class RadialMenu
{
    internal static readonly Proof Proof = new( ProofGroups.Demo, ProtocolNames.RadialMenu,
        "Pick tools, a colour and the size from the radial menu; move a board.", [ProofOptions.AppOption], [], [], Run );

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        await using var overlay = await OwnedOverlay
            .Start( options, 1280, 800, cancellation: cancellation )
            .ConfigureAwait( false );

        var config = overlay.Config( LocalNames.RadialJson,
            new JsonObject
            {
                [ToolingTokens.PropertyNames.SchemaVersion] = 1,
                [PropertyNames.Overlay] = new JsonObject { [PropertyNames.DefaultMode] = "whiteboard" },
                [PropertyNames.Session] = new JsonObject { [ToolingTokens.PropertyNames.Save] = false }
            } );

        var app = await overlay
            .Launch( "app", [CliOptions.Active, CliOptions.Verbose, CliOptions.Config, config], cancellation: cancellation )
            .ConfigureAwait( false );

        var result = new JsonObject( );

        async Task<AppSnapshot> Snapshot( ) => await app
            .Snapshot( cancellation: cancellation )
            .ConfigureAwait( false );

        async Task Until( Func<AppSnapshot, bool> condition, string what ) => await OwnedOverlay
            .WaitAsync( async ( ) => condition( await Snapshot( )
                .ConfigureAwait( false ) ), app.Process, what, cancellation: cancellation )
            .ConfigureAwait( false );

        static bool Open( AppSnapshot snapshot ) => snapshot
            .Nodes( LocalNames.RadialPen )
            .Any( );

        static string Tool( AppSnapshot snapshot ) => snapshot
            .Nodes( PropertyNames.StatusPartTools )
            .Single( )[PropertyNames.Label]!.GetValue<string>( );

        static (int X, int Y) At( AppSnapshot snapshot, string key ) => OwnedOverlay.Center( snapshot
            .Nodes( key )
            .Single( ) );

        await overlay
            .Point( "drag 200 600 420 660", cancellation )
            .ConfigureAwait( false );

        await Until( snapshot => snapshot.Shapes.Count == 1, "The first stroke" )
            .ConfigureAwait( false );

        // A middle click opens the menu there; hovering Shapes opens its tools, and a click on Rectangle picks it.
        await overlay
            .Point( "warp 640 400\ndown middle\nup middle", cancellation )
            .ConfigureAwait( false );

        await Until( Open, "The radial menu after a middle click" )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( LocalNames.OpenPng )
            .ConfigureAwait( false );

        var shapes = At( await Snapshot( )
            .ConfigureAwait( false ), LocalNames.RadialShapes );

        await overlay
            .Point( $"move {shapes.X} {shapes.Y}", cancellation )
            .ConfigureAwait( false );

        await Until( snapshot => snapshot
                .Nodes( LocalNames.RadialRectangle )
                .Any( ), "The Shapes group opening on hover" )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( LocalNames.ShapesPng )
            .ConfigureAwait( false );

        var rectangle = At( await Snapshot( )
            .ConfigureAwait( false ), LocalNames.RadialRectangle );

        await overlay
            .Point( $"click {rectangle.X} {rectangle.Y}", cancellation )
            .ConfigureAwait( false );

        await Until( snapshot => !Open( snapshot ) && Tool( snapshot ) == TokenNames.Rectangle, "Rectangle chosen and the menu closed" )
            .ConfigureAwait( false );

        result[LocalNames.MiddleClickOpensAndGroupToolPicks] = true;

        // A held middle press flicked up and right picks the Highlighter by direction, before the menu shows.
        await overlay
            .Point( "warp 640 400\ndown middle\nmove 740 300\nup middle", cancellation )
            .ConfigureAwait( false );

        await Until( snapshot => !Open( snapshot ) && Tool( snapshot ) == LocalNames.Highlighter, "The Highlighter flicked" )
            .ConfigureAwait( false );

        result[LocalNames.FlickPicksByDirection] = true;

        // A colour applies to the next drawing and is marked the next time.
        await overlay
            .Point( "warp 640 400\ndown middle\nup middle", cancellation )
            .ConfigureAwait( false );

        await Until( Open, "The radial menu again" )
            .ConfigureAwait( false );

        var pen = At( await Snapshot( )
            .ConfigureAwait( false ), LocalNames.RadialPen );

        await overlay
            .Point( $"click {pen.X} {pen.Y}", cancellation )
            .ConfigureAwait( false );

        await Until( snapshot => Tool( snapshot ) == ToolingTokens.TokenNames.Pen, "The Pen chosen" )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 640 400\ndown middle\nup middle", cancellation )
            .ConfigureAwait( false );

        await Until( Open, "The radial menu for a colour" )
            .ConfigureAwait( false );

        var color = At( await Snapshot( )
            .ConfigureAwait( false ), LocalNames.RadialColor2 );

        await overlay
            .Point( $"click {color.X} {color.Y}", cancellation )
            .ConfigureAwait( false );

        await Until( snapshot => !Open( snapshot ), "The menu closing after a colour" )
            .ConfigureAwait( false );

        await overlay
            .Point( "warp 640 400\ndown middle\nup middle", cancellation )
            .ConfigureAwait( false );

        await Until( snapshot => snapshot
                                     .Nodes( LocalNames.RadialColor2 )
                                     .SingleOrDefault( )?[PropertyNames.Value]
                                     ?.GetValue<float>( ) ==
                                 1, "The chosen colour marked" )
            .ConfigureAwait( false );

        result[LocalNames.ColorApplies] = true;

        // The wheel steps the size with the menu open, and the gauge drags it.
        var before = (await Snapshot( )
                .ConfigureAwait( false ))
            .Nodes( PropertyNames.RadialSize )
            .Single( )[PropertyNames.Label]!.GetValue<string>( );

        await overlay
            .Point( "warp 1100 700\nscroll -3", cancellation )
            .ConfigureAwait( false );

        await Until( snapshot => Open( snapshot ) &&
                                 snapshot
                                     .Nodes( PropertyNames.RadialSize )
                                     .Single( )[PropertyNames.Label]!.GetValue<string>( ) !=
                                 before, "The wheel changing the size" )
            .ConfigureAwait( false );

        var gauge = At( await Snapshot( )
            .ConfigureAwait( false ), PropertyNames.RadialSize );

        await overlay
            .Point( $"warp {gauge.X} {gauge.Y}\ndown\nmove {gauge.X + 180} {gauge.Y + 184}\nup", cancellation )
            .ConfigureAwait( false );

        await Until( snapshot => snapshot
                                     .Nodes( PropertyNames.RadialSize )
                                     .Single( )[PropertyNames.Value]!.GetValue<float>( ) >
                                 0.8f, "The gauge dragged" )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( LocalNames.SizePng )
            .ConfigureAwait( false );

        result[LocalNames.WheelAndGaugeChangeSize] = true;
        await overlay
            .Press( ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );

        await Until( snapshot => !Open( snapshot ), "Escape closing the menu" )
            .ConfigureAwait( false );

        // The status bar's tool opens the menu at it.
        var status = At( await Snapshot( )
            .ConfigureAwait( false ), PropertyNames.StatusPartTools );

        await overlay
            .Point( $"click {status.X} {status.Y}", cancellation )
            .ConfigureAwait( false );

        await Until( Open, "The status bar's tool opening the menu" )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( LocalNames.StatusPng )
            .ConfigureAwait( false );

        await overlay
            .Press( ConfigTokens.PropertyNames.Escape )
            .ConfigureAwait( false );

        await Until( snapshot => !Open( snapshot ), "Escape closing the menu from the status bar" )
            .ConfigureAwait( false );

        result[LocalNames.StatusToolOpensMenu] = true;
        Proof.Require( (await Snapshot( )
                           .ConfigureAwait( false )).Shapes.Count ==
                       1, "The radial menu's clicks must not draw" );

        result[LocalNames.MenuDrawsNothing] = true;

        // Space+drag moves the board with the stroke on it, and the status bar's Moved puts it back.
        await overlay
            .Point( "warp 640 400\nkeydown space\nsleep 100\ndown\nmove 520 340\nup\nkeyup space", cancellation )
            .ConfigureAwait( false );

        await Until( snapshot => snapshot
                .Nodes( LocalNames.StatusPartBoard )
                .Any( ), "The board moving" )
            .ConfigureAwait( false );

        var moved = await Snapshot( )
            .ConfigureAwait( false );

        var offset = moved.State[PropertyNames.Viewport]![LocalNames.Offset]!;
        Proof.Require( offset[PropertyNames.X]!.GetValue<float>( ) > 100 && offset[PropertyNames.Y]!.GetValue<float>( ) > 40,
            "The board moved by the drag, not " + offset );

        Proof.Require( moved.Shapes.Count == 1, "Space+drag must not draw" );
        await overlay
            .Screenshot( LocalNames.MovedPng )
            .ConfigureAwait( false );

        var board = At( moved, LocalNames.StatusPartBoard );
        await overlay
            .Point( $"click {board.X} {board.Y}", cancellation )
            .ConfigureAwait( false );

        await Until( snapshot => !snapshot
                .Nodes( LocalNames.StatusPartBoard )
                .Any( ), "Moved putting the board back" )
            .ConfigureAwait( false );

        result[LocalNames.SpaceDragMovesBoardAndStatusPutsItBack] = true;

        // Undo all and Redo all from the palette.
        await overlay
            .Palette( "undo all" )
            .ConfigureAwait( false );

        await Until( snapshot => snapshot.Shapes.Count == 0, "Undo all" )
            .ConfigureAwait( false );

        await overlay
            .Palette( "redo all" )
            .ConfigureAwait( false );

        await Until( snapshot => snapshot.Shapes.Count == 1, "Redo all" )
            .ConfigureAwait( false );

        result[LocalNames.UndoAllAndRedoAll] = true;

        await app
            .Stop( HarnessSignal.Terminate )
            .ConfigureAwait( false );

        return result;
    }
}

file static class LocalNames
{
    internal const string ColorApplies = "color_applies";

    internal const string FlickPicksByDirection = "flick_picks_by_direction";

    internal const string Highlighter = "Highlighter";

    internal const string MenuDrawsNothing = "menu_draws_nothing";

    internal const string MiddleClickOpensAndGroupToolPicks = "middle_click_opens_and_group_tool_picks";

    internal const string MovedPng = "moved.png";

    internal const string Offset = "Offset";

    internal const string OpenPng = "open.png";

    internal const string RadialColor2 = "radial-color:2";

    internal const string RadialJson = "radial.json";

    internal const string RadialPen = "radial:Pen";

    internal const string RadialRectangle = "radial:Rectangle";

    internal const string RadialShapes = "radial:Shapes";

    internal const string ShapesPng = "shapes.png";

    internal const string SizePng = "size.png";

    internal const string SpaceDragMovesBoardAndStatusPutsItBack = "space_drag_moves_board_and_status_puts_it_back";

    internal const string StatusPartBoard = "status-part:Board";

    internal const string StatusPng = "status.png";

    internal const string StatusToolOpensMenu = "status_tool_opens_menu";

    internal const string UndoAllAndRedoAll = "undo_all_and_redo_all";

    internal const string WheelAndGaugeChangeSize = "wheel_and_gauge_change_size";
}
