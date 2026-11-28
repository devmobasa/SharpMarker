using SkiaSharp;

namespace SharpMarker.Proofs.Showcases;

internal sealed partial class Showcase
{
    private async Task Halo( )
    {
        Caption( "" );
        await overlay
            .Palette( "Halo around ink" )
            .ConfigureAwait( false );

        await Stroke( 220, 510, 1080, 510, 1300 )
            .ConfigureAwait( false );

        await Move( 1140, 600, 200 )
            .ConfigureAwait( false );

        Begin( "Dark ink on a dark window  /  Halo off" );
        await Pause( 1000 )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( LocalNames.HaloOffPng )
            .ConfigureAwait( false );

        Caption( "" );
        await overlay
            .Palette( "Halo around ink" )
            .ConfigureAwait( false );

        await Until( snapshot => !snapshot
                .Nodes( PropertyNames.PaletteQuery )
                .Any( ), "Halo command completed" )
            .ConfigureAwait( false );

        Caption( "Halo on  /  The ink keeps its colour and gains a rim" );
        await Pause( 1200 )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( LocalNames.HaloLivePng )
            .ConfigureAwait( false );

        Caption( "" );
        await overlay
            .Chord( PropertyNames.F, "ctrl", "shift" )
            .ConfigureAwait( false );

        await Until( snapshot => snapshot
                                     .State[PropertyNames.Viewport]?[PropertyNames.Frozen]?[PropertyNames.Verified]
                                     ?.GetValue<bool>( ) ==
                                 true, "A verified frozen desktop" )
            .ConfigureAwait( false );

        Caption( "Auto + Freeze  /  Only the dark stretch needs a rim" );
        await Pause( 1400 )
            .ConfigureAwait( false );

        var frozen = await overlay
            .Screenshot( LocalNames.HaloFrozenPng )
            .ConfigureAwait( false );

        using ( var image = Png.Load( frozen ) )
        {
            Proof.Require( image.GetPixel( 880, 498 )
                               .Red >
                           150 &&
                           image.GetPixel( 400, 498 )
                               .Red <
                           240, "Auto must rim the black ink over the dark editor only." );
        }

        Caption( "" );
        await overlay
            .Chord( PropertyNames.W, "ctrl" )
            .ConfigureAwait( false );

        await Stroke( 250, 350, 1000, 350, 650 )
            .ConfigureAwait( false );

        await Until( snapshot => snapshot
                                     .ActiveScene[PropertyNames.Board]
                                     ?.GetValue<string>( ) ==
                                 TokenNames.Whiteboard &&
                                 snapshot.Shapes.Count == 1, "Dark ink on the whiteboard" )
            .ConfigureAwait( false );

        Caption( "Auto on whiteboard  /  Dark ink already has contrast" );
        await Pause( 1100 )
            .ConfigureAwait( false );

        Caption( "" );
        await overlay
            .Palette( "Color white" )
            .ConfigureAwait( false );

        await Stroke( 250, 490, 1000, 490, 650 )
            .ConfigureAwait( false );

        await Move( 1130, 600, 200 )
            .ConfigureAwait( false );

        using var board = Png.Load( await overlay
            .Screenshot( LocalNames.HaloBoardPng )
            .ConfigureAwait( false ) );

        Proof.Require( board.GetPixel( 500, 478 )
                           .Red <
                       200 &&
                       board.GetPixel( 500, 338 )
                           .Red >
                       240, "Only light ink must have a rim on the whiteboard." );

        Caption( "Light ink gets a dark rim  /  Dark ink gets none" );
        await Pause( 1200 )
            .ConfigureAwait( false );
    }
}

file static class LocalNames
{
    internal const string HaloBoardPng = "halo-board.png";

    internal const string HaloFrozenPng = "halo-frozen.png";

    internal const string HaloLivePng = "halo-live.png";

    internal const string HaloOffPng = "halo-off.png";
}
