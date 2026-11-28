using System.Text.Json.Nodes;
using SharpMarker.Proofs.Demos;
using SkiaSharp;

namespace SharpMarker.Proofs.Tests;

public sealed class PngCheckerFixtureTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sm-proof-phase9-" ).FullName;

    [Fact]
    public void TheCheckerboardStartsWithTheEvenColourAndAlternatesByCell( )
    {
        var path = Path.Combine( _root, "checker.png" );
        Png.SaveChecker( path, 6, 4, 2, new SKColor( 20, 90, 240, 255 ), new SKColor( 230, 30, 50, 255 ) );
        using var image = Png.Load( path );

        Assert.Equal( "#145AF0", Png.Hex( Png.Pixel( image, 1, 1 ) ) );
        Assert.Equal( "#E61E32", Png.Hex( Png.Pixel( image, 2, 0 ) ) );
        Assert.Equal( "#E61E32", Png.Hex( Png.Pixel( image, 0, 3 ) ) );
        Assert.Equal( "#145AF0", Png.Hex( Png.Pixel( image, 3, 3 ) ) );
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
