using System.Text.Json.Nodes;
using SharpMarker.Proofs.Spikes;

namespace SharpMarker.Proofs.Showcases;

internal sealed partial class Showcase
{
    /// <summary>
    /// Find text: the matches on the page light up; the next one is beyond the right edge, so the whiteboard moves left to show it and
    /// back for the one after. Then every board is searched, and the next matches open their page and their board. Captions read
    /// "keys  /  what happens"; the encoder shows each before its step.
    /// </summary>
    private async Task FindText( )
    {
        await WriteFindNotes( )
            .ConfigureAwait( false );

        Begin( "" );
        await Pause( 700 )
            .ConfigureAwait( false );

        await PeekRight( )
            .ConfigureAwait( false );

        await OpenFind( )
            .ConfigureAwait( false );

        await FindStep( ( ) => TypeSlowly( LocalNames.Query ), "1/3", "budget  /  Every match on the page lights up", 1800 )
            .ConfigureAwait( false );

        await FindStep( ( ) => overlay.Press( PropertyNames.Down ), "2/3", "↓  /  Find slides the board to matches off the screen", 2000 )
            .ConfigureAwait( false );

        await FindStep( ( ) => overlay.Press( PropertyNames.Down ), "3/3", "↓  /  …and back for the next one", 1700 )
            .ConfigureAwait( false );

        await FindStep( ( ) => ClickFind( LocalNames.FindScope ), "3/5", "All boards  /  Search every page and board", 1500 )
            .ConfigureAwait( false );

        await FindStep( ( ) => ClickFind( LocalNames.FindNext ), "4/5", "Next  /  Opens the page with the match", 1700 )
            .ConfigureAwait( false );

        await FindStep( ( ) => ClickFind( LocalNames.FindNext ), "5/5", "Next  /  …and switches boards too", 1700 )
            .ConfigureAwait( false );

        await CloseFind( )
            .ConfigureAwait( false );
    }

    /// <summary>Space and a drag move the whiteboard left to show the note past its right edge, then back, so the slide to it later reads.</summary>
    private async Task PeekRight( )
    {
        var keyboard = await HoldKeyboardDriver
            .Start( overlay, cancellation )
            .ConfigureAwait( false );

        await MoveBoard( keyboard, -LocalNames.BoardShift, LocalNames.PeekMs )
            .ConfigureAwait( false );

        await Pause( 1000 )
            .ConfigureAwait( false );

        await MoveBoard( keyboard, LocalNames.BoardShift, LocalNames.PeekMs )
            .ConfigureAwait( false );

        await keyboard
            .Finish( )
            .ConfigureAwait( false );

        await Move( 1100, 660, 300 )
            .ConfigureAwait( false );

        Caption( "Space + drag  /  The board is bigger than the screen" );
        await Pause( 500 )
            .ConfigureAwait( false );
    }

    private async Task OpenFind( )
    {
        await overlay
            .Chord( PropertyNames.F, "ctrl" )
            .ConfigureAwait( false );

        await Until( snapshot => snapshot
            .Nodes( LocalNames.FindField )
            .Any( ), "The find bar" )
            .ConfigureAwait( false );

        Caption( "Ctrl+F  /  Find text on the page" );
        await Pause( 1100 )
            .ConfigureAwait( false );
    }

    /// <summary>One step: act, wait until the bar counts the match it leads to, then caption the step and hold it.</summary>
    private async Task FindStep( Func<Task> act, string count, string caption, int hold )
    {
        Caption( "" );
        await act( )
            .ConfigureAwait( false );

        // A snapshot holds the overlay's thread while it writes, so the step's motion plays out before the first one.
        await Pause( LocalNames.MotionMs )
            .ConfigureAwait( false );

        await UntilCount( count, caption )
            .ConfigureAwait( false );

        Caption( caption );
        await Pause( hold )
            .ConfigureAwait( false );
    }

    private async Task CloseFind( )
    {
        Caption( "" );
        await overlay
            .Press( LocalNames.Escape )
            .ConfigureAwait( false );

        await Until( snapshot => !snapshot
            .Nodes( LocalNames.FindField )
            .Any( ), "The find bar closed" )
            .ConfigureAwait( false );

        Caption( "Esc  /  Close" );
        await Pause( 1000 )
            .ConfigureAwait( false );
    }

    /// <summary>
    /// Before the recording starts: on the whiteboard's first page three notes in view and one beyond its right edge; one note on the
    /// second page and one on the blackboard.
    /// </summary>
    private async Task WriteFindNotes( )
    {
        await Text( "Q3 budget review", 110, 330 )
            .ConfigureAwait( false );

        await Text( "Ship the board templates", 110, 440 )
            .ConfigureAwait( false );

        await Text( "Budget: two more tablets", 420, 530 )
            .ConfigureAwait( false );

        await WriteOffscreenNote( )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.N, "ctrl", "alt" )
            .ConfigureAwait( false );

        await Text( "Sign off the budget on Friday", 170, 380 )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.B, "ctrl" )
            .ConfigureAwait( false );

        await Text( "Last year's budget notes", 210, 350 )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.W, "ctrl" )
            .ConfigureAwait( false );

        await overlay
            .Palette( LocalNames.PreviousPage )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.F )
            .ConfigureAwait( false );

        await Move( 1100, 660, 200 )
            .ConfigureAwait( false );

        await Until( snapshot => snapshot.Shapes.Count == 4, "The first page with its four notes" )
            .ConfigureAwait( false );
    }

    /// <summary>A note beyond the page's right edge: Space and a drag move the whiteboard left, the note is written, and it moves back.</summary>
    private async Task WriteOffscreenNote( )
    {
        var keyboard = await HoldKeyboardDriver
            .Start( overlay, cancellation )
            .ConfigureAwait( false );

        await MoveBoard( keyboard, -LocalNames.BoardShift )
            .ConfigureAwait( false );

        await Text( "Budget appendix: rentals", 560, 440 )
            .ConfigureAwait( false );

        await MoveBoard( keyboard, LocalNames.BoardShift )
            .ConfigureAwait( false );

        await keyboard
            .Finish( )
            .ConfigureAwait( false );
    }

    /// <summary>Moves the whiteboard <paramref name="shift"/> pixels sideways with the Pen chosen, Space held and a drag below the notes.</summary>
    private async Task MoveBoard( HoldKeyboardDriver keyboard, int shift, int milliseconds = LocalNames.SetupDragMs )
    {
        await overlay
            .Press( PropertyNames.F )
            .ConfigureAwait( false );

        await keyboard
            .Send( LocalNames.SpaceDown )
            .ConfigureAwait( false );

        await Stroke( LocalNames.DragCentre - shift / 2, LocalNames.DragRow, LocalNames.DragCentre + shift / 2, LocalNames.DragRow, milliseconds )
            .ConfigureAwait( false );

        await keyboard
            .Send( LocalNames.SpaceUp )
            .ConfigureAwait( false );
    }

    /// <summary>One key at a time, as a person types, so the field fills visibly.</summary>
    internal async Task TypeSlowly( string text )
    {
        foreach ( var letter in text )
        {
            await overlay
                .Type( letter.ToString( ) )
                .ConfigureAwait( false );
        }
    }

    private async Task ClickFind( string key )
    {
        var node = await NodeOf( key )
            .ConfigureAwait( false );

        await ClickAt( node )
            .ConfigureAwait( false );
    }

    private Task<AppSnapshot> UntilCount( string count, string message ) => Until( snapshot => snapshot
        .Nodes( LocalNames.FindCount )
        .Any( node => Label( node ) == count ), message );
}

file static class LocalNames
{
    internal const string FindField = "find-text:field";

    internal const string FindCount = "find-text:count";

    internal const string FindScope = "find-text:scope";

    internal const string FindNext = "find-text:next";

    internal const string Query = "budget";

    internal const string PreviousPage = "Previous page";

    internal const string Escape = "Escape";

    internal const string SpaceDown = "down Space";

    internal const string SpaceUp = "up Space";

    /// <summary>How far the whiteboard moves to place the note beyond the right edge, in output pixels.</summary>
    internal const int BoardShift = 800;

    internal const int DragCentre = 640;

    internal const int DragRow = 690;

    internal const int SetupDragMs = 400;

    internal const int PeekMs = 1100;

    /// <summary>Longer than any slide a step starts, so polling for its result never cuts the motion short.</summary>
    internal const int MotionMs = 500;
}
