namespace SharpMarker.Proofs.Showcases;

internal sealed partial class Showcase
{
    private async Task CommandPalette( )
    {
        await Text( "Launch a good idea.", 210, 620 )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.F )
            .ConfigureAwait( false );

        await Move( 1140, 650, 200 )
            .ConfigureAwait( false );

        Begin( "" );
        await Pause( 500 )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.K, "ctrl" )
            .ConfigureAwait( false );

        var airborne = await app
            .Snapshot( LocalNames.PaletteAirbornePng, cancellation )
            .ConfigureAwait( false );

        Proof.Require( airborne
            .Nodes( PropertyNames.PaletteLanding )
            .Any( ), "Capture the real landing while its thrusters are visible." );

        Caption( "Ctrl+K  /  Open the command palette" );
        await Until( snapshot => snapshot
                                     .Nodes( PropertyNames.PaletteQuery )
                                     .Any( ) &&
                                 !snapshot
                                     .Nodes( PropertyNames.PaletteLanding )
                                     .Any( ), "The flames going out and smoke clearing" )
            .ConfigureAwait( false );

        Caption( "The palette has landed  /  Smoke cleared" );
        await Pause( 1300 )
            .ConfigureAwait( false );

        Caption( "" );
        await overlay
            .Key( CliOptions.D, "90", "rectangle tool" )
            .ConfigureAwait( false );

        await Until( snapshot => snapshot
                .Nodes( PropertyNames.PaletteQuery )
                .Any( node => Label( node )
                    .Contains( "rectangle tool", StringComparison.OrdinalIgnoreCase ) ), "The typed command query" )
            .ConfigureAwait( false );

        Caption( "Search for a command  /  rectangle tool" );
        await Pause( 1200 )
            .ConfigureAwait( false );

        Caption( "" );
        await overlay
            .Press( PropertyNames.Return )
            .ConfigureAwait( false );

        await Until( snapshot => !snapshot
                                     .Nodes( PropertyNames.PaletteQuery )
                                     .Any( ) &&
                                 snapshot
                                     .Nodes( PropertyNames.StatusPartTools )
                                     .Any( node => Label( node ) == TokenNames.Rectangle ), "Enter runs Rectangle tool" )
            .ConfigureAwait( false );

        Caption( "Enter  /  Rectangle tool is ready" );
        await Pause( 900 )
            .ConfigureAwait( false );

        Caption( "" );
        await Stroke( 360, 320, 880, 510, 850 )
            .ConfigureAwait( false );

        await Until( snapshot => snapshot.Shapes.Count == 2, "A rectangle drawn with the chosen command" )
            .ConfigureAwait( false );

        Caption( "Draw with the chosen tool" );
        await Pause( 1600 )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( LocalNames.PaletteCommandResultPng )
            .ConfigureAwait( false );
    }
}

file static class LocalNames
{
    internal const string PaletteAirbornePng = "palette-airborne.png";

    internal const string PaletteCommandResultPng = "palette-command-result.png";
}
