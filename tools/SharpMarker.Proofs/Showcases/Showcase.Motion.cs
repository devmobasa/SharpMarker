namespace SharpMarker.Proofs.Showcases;

internal sealed partial class Showcase
{
    /// <summary>
    /// Motion: pages slide in page order, boards crossfade, the boards panel grows into place, a dragged page drops at a card's edge with
    /// the neighbours parting for it, and the toolbar slides between layouts.
    /// </summary>
    private async Task Motion( )
    {
        await WriteMotionPages( )
            .ConfigureAwait( false );

        Begin( "" );
        await Pause( 700 )
            .ConfigureAwait( false );

        await Keys( "Ctrl+Alt+→  /  The next page slides in", 1200, (LocalNames.RightKey, ["ctrl", "alt"]), (LocalNames.RightKey, ["ctrl", "alt"]) )
            .ConfigureAwait( false );

        await Keys( "Ctrl+Alt+←  /  …and back, in page order", 1200, (LocalNames.LeftKey, ["ctrl", "alt"]), (LocalNames.LeftKey, ["ctrl", "alt"]) )
            .ConfigureAwait( false );

        await Keys( "Ctrl+B  ·  Ctrl+W  /  Boards change with a crossfade", 1400, (PropertyNames.B, ["ctrl"]), (PropertyNames.W, ["ctrl"]) )
            .ConfigureAwait( false );

        await OpenBoardsPanel( )
            .ConfigureAwait( false );

        await DragPageToFront( )
            .ConfigureAwait( false );

        await Keys( "Esc  /  The panel shrinks back to where it came from", 1400, (LocalNames.Escape, []) )
            .ConfigureAwait( false );

        Caption( "" );
        await overlay
            .Palette( LocalNames.SimpleToolbar )
            .ConfigureAwait( false );

        await Pause( 1300 )
            .ConfigureAwait( false );

        Caption( "Simple toolbar  /  The toolbar slides into its new layout" );
        await Pause( 1300 )
            .ConfigureAwait( false );
    }

    /// <summary>Before the recording: three numbered whiteboard pages and a blackboard page, back on the first.</summary>
    private async Task WriteMotionPages( )
    {
        await Text( "1   Intro", 110, 300 )
            .ConfigureAwait( false );

        foreach ( var title in new[] { "2   The plan", "3   Wrap-up" } )
        {
            await overlay
                .Chord( PropertyNames.N, "ctrl", "alt" )
                .ConfigureAwait( false );

            await Text( title, 110, 300 )
                .ConfigureAwait( false );
        }

        await overlay
            .Chord( PropertyNames.B, "ctrl" )
            .ConfigureAwait( false );

        await Text( "Ideas", 200, 330 )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.W, "ctrl" )
            .ConfigureAwait( false );

        for ( var page = 0; page < 2; page++ )
        {
            await overlay
                .Chord( LocalNames.LeftKey, "ctrl", "alt" )
                .ConfigureAwait( false );
        }

        await overlay
            .Press( PropertyNames.F )
            .ConfigureAwait( false );

        await Move( 1100, 660, 200 )
            .ConfigureAwait( false );

        await Pause( 600 )
            .ConfigureAwait( false );
    }

    /// <summary>Presses each chord with a pause between, so each motion plays out, then captions the step.</summary>
    private async Task Keys( string caption, int hold, params (string Key, string[] Modifiers)[] chords )
    {
        Caption( "" );
        foreach ( var (key, modifiers) in chords )
        {
            await overlay
                .Chord( key, modifiers )
                .ConfigureAwait( false );

            await Pause( 1000 )
                .ConfigureAwait( false );
        }

        Caption( caption );
        await Pause( hold )
            .ConfigureAwait( false );
    }

    private async Task OpenBoardsPanel( )
    {
        Caption( "" );
        await overlay
            .Chord( PropertyNames.B, "ctrl", "shift" )
            .ConfigureAwait( false );

        await Pause( LocalNames.MotionMs )
            .ConfigureAwait( false );

        await NodeOf( LocalNames.BoardsCard )
            .ConfigureAwait( false );

        Caption( "Ctrl+Shift+B  /  The boards panel grows into place" );
        await Pause( 1500 )
            .ConfigureAwait( false );
    }

    /// <summary>Drags the third page onto the first card's left edge, holds so the cards part for it, and drops it there.</summary>
    private async Task DragPageToFront( )
    {
        Caption( "" );
        var snapshot = await Until( snapshot => snapshot
            .Nodes( LocalNames.BoardsCard )
            .Count( ) >= 3, "Three page cards" )
            .ConfigureAwait( false );

        var cards = snapshot
            .Nodes( LocalNames.BoardsCard )
            .ToArray( );

        var (fromX, fromY) = Pixels( cards[2] );
        var (firstX, firstY) = Pixels( cards[0] );
        var edge = firstX - ( int ) Math.Round( Width( cards[0] ) * ChapterScale * 0.38 );
        await Move( fromX, fromY, 400 )
            .ConfigureAwait( false );

        await overlay
            .Point( "down", cancellation )
            .ConfigureAwait( false );

        await Move( edge, firstY, 1100 )
            .ConfigureAwait( false );

        await Pause( 900 )
            .ConfigureAwait( false );

        await overlay
            .Point( "up", cancellation )
            .ConfigureAwait( false );

        await Pause( LocalNames.MotionMs )
            .ConfigureAwait( false );

        Caption( "Drag a page  /  Drop it on a card's edge to put it there" );
        await Pause( 1500 )
            .ConfigureAwait( false );
    }

    private static double Width( System.Text.Json.Nodes.JsonObject node ) =>
        node[LocalNames.RightBound]!.GetValue<double>( ) - node[LocalNames.LeftBound]!.GetValue<double>( );
}

file static class LocalNames
{
    internal const string BoardsCard = "boards:card";

    internal const string SimpleToolbar = "Simple toolbar";

    internal const string Escape = "Escape";

    internal const string LeftKey = "Left";

    internal const string RightKey = "Right";

    internal const string LeftBound = "Left";

    internal const string RightBound = "Right";

    internal const int MotionMs = 500;
}
