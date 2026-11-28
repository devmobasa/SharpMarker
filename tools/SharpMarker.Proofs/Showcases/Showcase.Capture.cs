namespace SharpMarker.Proofs.Showcases;

internal sealed partial class Showcase
{
    private async Task Capture( )
    {
        await Stroke( 245, 390, 570, 390, 450 )
            .ConfigureAwait( false );

        Begin( "" );
        await overlay
            .Palette( "Capture region with review" )
            .ConfigureAwait( false );

        await Until( snapshot => snapshot
                .Nodes( PropertyNames.RegionPicker )
                .Any( ), "The frozen region picker" )
            .ConfigureAwait( false );

        Caption( "Capture region with review  /  Choose an area" );
        await Pause( 600 )
            .ConfigureAwait( false );

        Caption( "" );
        await Stroke( 150, 210, 970, 550, 900 )
            .ConfigureAwait( false );

        await Until( snapshot => snapshot
                .Nodes( PropertyNames.ReviewImage )
                .Any( ), "The review card" )
            .ConfigureAwait( false );

        await Move( 1140, 650, 200 )
            .ConfigureAwait( false );

        await overlay
            .Key( CliOptions.CliOptionsM, "ctrl", CliOptions.CliOptionsM, "shift", CliOptions.K, "Left",
                CliOptions.K, "Up", CliOptions.K, "Left", CliOptions.K, "Up",
                CliOptions.M, "shift", CliOptions.M, "ctrl" )
            .ConfigureAwait( false );

        await Until( snapshot => snapshot
                .Nodes( PropertyNames.ReviewLabel )
                .Any( node => Label( node )
                    .StartsWith( "800 × 320", StringComparison.Ordinal ) ), "The trimmed native dimensions" )
            .ConfigureAwait( false );

        Caption( "Ctrl+arrows trim  /  Shift takes ten pixels at a time" );
        await Pause( 1000 )
            .ConfigureAwait( false );

        Caption( "" );
        await overlay
            .Press( PropertyNames.D )
            .ConfigureAwait( false );

        await Until( snapshot => snapshot
                                     .Nodes( PropertyNames.ReviewImage )
                                     .Any( ) &&
                                 !ReviewInk( snapshot ), "The rendered review hides drawings" )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( ProtocolNames.ReviewRawPng )
            .ConfigureAwait( false );

        Caption( "D hides drawings  /  The frozen desktop stays the same" );
        await Pause( 900 )
            .ConfigureAwait( false );

        Caption( "" );
        await overlay
            .Press( PropertyNames.D )
            .ConfigureAwait( false );

        await Until( ReviewInk, "The rendered review restores drawings" )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( LocalNames.ReviewInkPng )
            .ConfigureAwait( false );

        Caption( "D brings the drawings back" );
        await Pause( 900 )
            .ConfigureAwait( false );

        Caption( "Copy, Save or Both  /  Enter chooses Both" );
        await Pause( 900 )
            .ConfigureAwait( false );

        Caption( "" );
        await overlay
            .Press( PropertyNames.Return )
            .ConfigureAwait( false );

        await Until( snapshot => !snapshot
                                     .Nodes( PropertyNames.ReviewImage )
                                     .Any( ) &&
                                 snapshot
                                     .Ui.OfType<System.Text.Json.Nodes.JsonObject>( )
                                     .Any( node => Label( node )
                                         .Contains( "Saved showcase.png", StringComparison.Ordinal ) ), "The successful result toast" )
            .ConfigureAwait( false );

        var copied = overlay.Private( "TMPDIR", LocalNames.FakeClipboardPng );
        var saved = overlay.Private( "TMPDIR", LocalNames.CapturesShowcasePng );
        Proof.Require( File.Exists( copied ) &&
                       File.Exists( saved ) &&
                       File
                           .ReadAllBytes( copied )
                           .SequenceEqual( File.ReadAllBytes( saved ) ), "Both must save and send identical PNG bytes to the file-backed fake clipboard." );

        File.Copy( copied, Path.Combine( overlay.Output, LocalNames.FakeClipboardPng ) );
        Caption( "Saved + copied  /  File-backed fake clipboard" );
        await Pause( 1700 )
            .ConfigureAwait( false );

        await overlay
            .Screenshot( ProtocolNames.ReviewDeliveredPng )
            .ConfigureAwait( false );
    }

    private static bool ReviewInk( AppSnapshot snapshot )
    {
        using var image = Png.Load( snapshot.Image );
        var red = 0;
        for ( var y = 180; y < 600; y++ )
        {
            for ( var x = 100; x < 1100; x++ )
            {
                var pixel = image.GetPixel( x, y );
                red += pixel is { Red: > 180, Green: < 100, Blue: < 100 } ? 1 : 0;
            }
        }

        return snapshot
                   .Nodes( PropertyNames.ReviewImage )
                   .Any( ) &&
               red > 50;
    }
}

file static class LocalNames
{
    internal const string CapturesShowcasePng = "captures/showcase.png";

    internal const string FakeClipboardPng = "fake-clipboard.png";

    internal const string ReviewInkPng = "review-ink.png";
}
