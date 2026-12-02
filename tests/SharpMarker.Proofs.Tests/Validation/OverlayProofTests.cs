using System.Diagnostics;
using System.Text.Json.Nodes;
using SharpMarker.Proofs.Validation;
using SkiaSharp;

namespace SharpMarker.Proofs.Tests;

public sealed class OverlayProofTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sm-proof-overlay-" ).FullName;

    [Fact]
    [Trait( "Category", "Unix" )]
    public async Task ARejectedPointerCommandFailsTheStepEvenWhenTheHelperExitsCleanly( )
    {
        var trace = Path.Combine( _root, "pointer-1.trace" );
        var received = Path.Combine( _root, "received" );
        using var helper = StandIn( $"echo 'bad command: drag 75.0 100 250 100' > '{trace}'; cat > '{received}'" );

        var error = await Assert.ThrowsAsync<ProofFailure>( ( ) => OwnedOverlay.RunOnce( helper, trace, "drag 75.0 100 250 100",
            TestContext.Current.CancellationToken ) );

        Assert.Equal( 0, helper.ExitCode );
        Assert.Contains( "rejected", error.Message, StringComparison.Ordinal );
        Assert.Equal( "drag 75.0 100 250 100\nup\nup middle\nup right\n", await File.ReadAllTextAsync( received, TestContext.Current.CancellationToken ) );
    }

    [Fact]
    [Trait( "Category", "Unix" )]
    public async Task AHelperThatFailsWithoutRejectingACommandStillFailsTheStep( )
    {
        var trace = Path.Combine( _root, "pointer-1.trace" );
        using var helper = StandIn( $"echo 'connect: no display' > '{trace}'; cat > /dev/null; exit 1" );

        var error = await Assert.ThrowsAsync<ProofFailure>( ( ) => OwnedOverlay.RunOnce( helper, trace, "warp 2 680", TestContext.Current.CancellationToken ) );

        Assert.Contains( "exit code 1", error.Message, StringComparison.Ordinal );
    }

    [Fact]
    public void TheFullFrameComparisonCatchesAlphaOnlyDifferencesAndRecordsTheirBounds( )
    {
        using var live = Solid( new SKColor( 10, 20, 30, 254 ) );
        using var expected = Solid( new SKColor( 10, 20, 30, 255 ) );

        Assert.Throws<ProofFailure>( ( ) => PixelProofs.Compare( _root, live, expected, new JsonObject { ["scale"] = 1 }, "differ at" ) );

        var result = JsonNode.Parse( File.ReadAllText( Path.Combine( _root, "result.json" ) ) )!;
        Assert.Equal( [0, 0, 640, 360], result["different_pixels_bounds"]!
            .AsArray( )
            .Select( value => value!.GetValue<int>( ) ) );

        Assert.True( File.Exists( Path.Combine( _root, "difference.png" ) ) );
    }

    [Fact]
    public void EqualFramesPassAndRecordNoDifferentPixels( )
    {
        using var live = Solid( new SKColor( 10, 20, 30, 255 ) );
        using var expected = Solid( new SKColor( 10, 20, 30, 255 ) );

        PixelProofs.Compare( _root, live, expected, new JsonObject { ["scale"] = 1 }, "differ at" );

        var result = JsonNode.Parse( File.ReadAllText( Path.Combine( _root, "result.json" ) ) )!;
        Assert.True( result
            .AsObject( )
            .ContainsKey( "different_pixels_bounds" ) );

        Assert.Null( result["different_pixels_bounds"] );
    }

    /// <summary>A shell standing in for the pointer helper, reading its script on standard input.</summary>
    private static Process StandIn( string script )
    {
        var info = new ProcessStartInfo( "/bin/sh" ) { RedirectStandardInput = true };
        info.ArgumentList.Add( "-c" );
        info.ArgumentList.Add( script );

        return Process.Start( info ) ?? throw new InvalidOperationException( "Could not start the stand-in helper." );
    }

    private static SKBitmap Solid( SKColor color )
    {
        var image = new SKBitmap( 640, 360, SKColorType.Rgba8888, SKAlphaType.Unpremul );
        image.Erase( color );

        return image;
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
