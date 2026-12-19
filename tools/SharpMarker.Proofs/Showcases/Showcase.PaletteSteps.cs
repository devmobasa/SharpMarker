namespace SharpMarker.Proofs.Showcases;

internal sealed partial class Showcase
{
    /// <summary>
    /// The command palette: one search over commands, boards and pages; a colour step that previews on the selected drawing and applies
    /// with Enter; every page with its board; and a theme previewed live that Escape takes back.
    /// </summary>
    private async Task PaletteSteps( )
    {
        await WritePaletteNotes( )
            .ConfigureAwait( false );

        Begin( "" );
        await Pause( 700 )
            .ConfigureAwait( false );

        await SearchPalette( LocalNames.PageQuery, "Ctrl+K  /  One search for commands, boards, pages and more", 2200 )
            .ConfigureAwait( false );

        await ClosePalette( )
            .ConfigureAwait( false );

        await OpenStep( LocalNames.ColourQuery, LocalNames.ColourStep )
            .ConfigureAwait( false );

        await PreviewDown( 3, "Colour…  /  Each colour previews on the selected drawing" )
            .ConfigureAwait( false );

        await PressAndClose( PropertyNames.Return, "Enter  /  Applies the colour" )
            .ConfigureAwait( false );

        await OpenStep( LocalNames.PageStepQuery, LocalNames.PageStep )
            .ConfigureAwait( false );

        Caption( "Go to page…  /  Every page, with its board and place" );
        await Pause( 2200 )
            .ConfigureAwait( false );

        await PreviewDown( 3, "" )
            .ConfigureAwait( false );

        await PressAndClose( PropertyNames.Return, "Enter  /  Opens it, on whichever board it is" )
            .ConfigureAwait( false );

        await OpenStep( LocalNames.ThemeQuery, LocalNames.ThemeStep )
            .ConfigureAwait( false );

        await PreviewDown( 2, "Interface theme…  /  Each theme previews on the spot" )
            .ConfigureAwait( false );

        await overlay
            .Press( LocalNames.Escape )
            .ConfigureAwait( false );

        await PressAndClose( LocalNames.Escape, "Esc  /  Leaves everything as it was" )
            .ConfigureAwait( false );
    }

    /// <summary>Before the recording: a note and a stroke on the whiteboard's first page, selected; a second page; a blackboard page.</summary>
    private async Task WritePaletteNotes( )
    {
        await Text( "Q3 plan", 110, 300 )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.F )
            .ConfigureAwait( false );

        await Stroke( 110, 420, 640, 470, 500 )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.N, "ctrl", "alt" )
            .ConfigureAwait( false );

        await Text( "Retro notes", 170, 330 )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.B, "ctrl" )
            .ConfigureAwait( false );

        await Text( "Ideas", 200, 330 )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.W, "ctrl" )
            .ConfigureAwait( false );

        await overlay
            .Palette( LocalNames.PreviousPage )
            .ConfigureAwait( false );

        await overlay
            .Press( LocalNames.V )
            .ConfigureAwait( false );

        await overlay
            .Chord( LocalNames.A, "ctrl" )
            .ConfigureAwait( false );

        await Move( 1100, 660, 200 )
            .ConfigureAwait( false );

        await Until( snapshot => snapshot.Shapes.Count == 2, "The first page with its note and stroke" )
            .ConfigureAwait( false );
    }

    private async Task SearchPalette( string query, string caption, int hold )
    {
        await overlay
            .Chord( PropertyNames.K, "ctrl" )
            .ConfigureAwait( false );

        await NodeOf( PropertyNames.PaletteQuery )
            .ConfigureAwait( false );

        await TypeSlowly( query )
            .ConfigureAwait( false );

        await Pause( LocalNames.MotionMs )
            .ConfigureAwait( false );

        Caption( caption );
        await Pause( hold )
            .ConfigureAwait( false );
    }

    /// <summary>Opens the palette, searches for a step and clicks its row, so the step's own list shows.</summary>
    private async Task OpenStep( string query, string step )
    {
        Caption( "" );
        await overlay
            .Chord( PropertyNames.K, "ctrl" )
            .ConfigureAwait( false );

        await NodeOf( PropertyNames.PaletteQuery )
            .ConfigureAwait( false );

        await TypeSlowly( query )
            .ConfigureAwait( false );

        var row = await NodeOf( LocalNames.PaletteRow, node => Label( node ) == step )
            .ConfigureAwait( false );

        await ClickAt( row )
            .ConfigureAwait( false );

        await NodeOf( LocalNames.PaletteChip )
            .ConfigureAwait( false );

        // Out to the side first: crossing the step's list would hover its rows and move the focus the arrows start from.
        var (_, y) = Pixels( row );
        await Move( 1200, y, 300 )
            .ConfigureAwait( false );

        await Move( 1100, 660, 300 )
            .ConfigureAwait( false );
    }

    /// <summary>Steps down the list <paramref name="rows"/> times, each row shown long enough for its preview to read.</summary>
    private async Task PreviewDown( int rows, string caption )
    {
        for ( var row = 0; row < rows; row++ )
        {
            await overlay
                .Press( PropertyNames.Down )
                .ConfigureAwait( false );

            await Pause( 800 )
                .ConfigureAwait( false );
        }

        if ( caption.Length > 0 )
        {
            Caption( caption );
            await Pause( 900 )
                .ConfigureAwait( false );
        }
    }

    private async Task PressAndClose( string key, string caption )
    {
        Caption( "" );
        await overlay
            .Press( key )
            .ConfigureAwait( false );

        await Pause( LocalNames.MotionMs )
            .ConfigureAwait( false );

        await Until( snapshot => !snapshot
            .Nodes( PropertyNames.PaletteQuery )
            .Any( ), "The palette closed" )
            .ConfigureAwait( false );

        Caption( caption );
        await Pause( 1700 )
            .ConfigureAwait( false );
    }

    private async Task ClosePalette( )
    {
        Caption( "" );
        await overlay
            .Press( LocalNames.Escape )
            .ConfigureAwait( false );

        await Until( snapshot => !snapshot
            .Nodes( PropertyNames.PaletteQuery )
            .Any( ), "The palette closed" )
            .ConfigureAwait( false );
    }
}

file static class LocalNames
{
    internal const string PaletteRow = "palette:row";

    internal const string PaletteChip = "palette:chip";

    internal const string PageQuery = "whiteboard";

    internal const string ColourQuery = "colour";

    internal const string ColourStep = "Colour…";

    internal const string PageStepQuery = "go to page";

    internal const string PageStep = "Go to page…";

    internal const string ThemeQuery = "theme";

    internal const string ThemeStep = "Interface theme…";

    internal const string PreviousPage = "Previous page";

    internal const string Escape = "Escape";

    internal const string A = "a";

    internal const string V = "v";

    internal const int MotionMs = 500;
}
