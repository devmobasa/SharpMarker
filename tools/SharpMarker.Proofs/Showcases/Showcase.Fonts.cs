using System.Text.Json.Nodes;

namespace SharpMarker.Proofs.Showcases;

internal sealed partial class Showcase
{
    private async Task Fonts( )
    {
        await Text( "Make room for a good idea.", 185, 390 )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.V )
            .ConfigureAwait( false );

        await overlay
            .Chord( PropertyNames.A, "ctrl" )
            .ConfigureAwait( false );

        var selected = await Until( snapshot => snapshot.Shapes.Count == 1 &&
                                                snapshot
                                                    .Nodes( PropertyNames.ToolbarFontFamily )
                                                    .Any( ), "Selected text and its style controls" )
            .ConfigureAwait( false );

        Begin( "Open the font picker from the text style row" );
        await Pause( 700 )
            .ConfigureAwait( false );

        Caption( "" );
        await Click( selected
                .Nodes( PropertyNames.ToolbarFontFamily )
                .Single( ) )
            .ConfigureAwait( false );

        await Until( snapshot => Demos.FontPicker.CatalogueFamily( snapshot.Ui ) is not null, "A loaded installed-font catalogue" )
            .ConfigureAwait( false );

        await overlay
            .Press( PropertyNames.Home )
            .ConfigureAwait( false );

        await Move( 1140, 600, 300 )
            .ConfigureAwait( false );

        Caption( "Installed fonts  /  Previews in their own faces" );
        await Pause( 1800 )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( LocalNames.FontFacesPng )
            .ConfigureAwait( false );

        Caption( "" );
        await overlay
            .Key( CliOptions.D, "100", "Monospace" )
            .ConfigureAwait( false );

        var filtered = await Until( snapshot => snapshot
                .Nodes( PropertyNames.FontsRow )
                .Any( node => Label( node ) == TokenNames.Monospace ), "Search finds Monospace" )
            .ConfigureAwait( false );

        Caption( "Search the catalogue  /  Monospace" );
        await Pause( 1100 )
            .ConfigureAwait( false );

        Caption( "" );
        await Click( filtered
                .Nodes( PropertyNames.FontsRow )
                .Single( node => Label( node ) == TokenNames.Monospace ) )
            .ConfigureAwait( false );

        await Until( snapshot => Family( snapshot ) == TokenNames.Monospace, "Monospace applied to existing text" )
            .ConfigureAwait( false );

        Caption( "Apply Monospace to the selected text" );
        await Move( 1130, 600, 250 )
            .ConfigureAwait( false );

        await Pause( 1000 )
            .ConfigureAwait( false );

        Caption( "" );
        await overlay
            .Chord( PropertyNames.T, "shift" )
            .ConfigureAwait( false );

        await Until( snapshot => Family( snapshot ) == LocalNames.Serif, "Shift+T cycles selected text" )
            .ConfigureAwait( false );

        Caption( "Shift+T  /  Cycle to Serif" );
        await Pause( 1400 )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( LocalNames.FontCycledPng )
            .ConfigureAwait( false );
    }

    private static string? Family( AppSnapshot snapshot ) => snapshot
        .Shapes.FirstOrDefault( )?[PropertyNames.TextStyle]?[PropertyNames.Family]
        ?.GetValue<string>( );

    private static string Label( JsonObject node ) => node[PropertyNames.Label]
                                                          ?.GetValue<string>( ) ??
                                                      "";
}

file static class LocalNames
{
    internal const string FontCycledPng = "font-cycled.png";

    internal const string FontFacesPng = "font-faces.png";

    internal const string Serif = "Serif";
}
