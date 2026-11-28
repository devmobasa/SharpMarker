using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class OwnerManualTests
{
    [Fact]
    public void ExportDimensionsComeFromThePngHeaderAndUnknownAnswersNeverPass( )
    {
        using var work = new Workspace( );
        var path = Path.Combine( work.Root, "export.png" );
        File.WriteAllBytes( path, Convert.FromHexString( "89504e470d0a1a0a0000000d4948445200000f0000000870" ) );
        Assert.Equal( (3840, 2160), OwnerManual.PngSize( path ) );
        File.WriteAllText( path, "not a PNG" );
        Assert.Throws<InvalidDataException>( ( ) => OwnerManual.PngSize( path ) );
        Assert.Equal( "pending", OwnerManual
            .Answer( "s" )["result"]!.GetValue<string>( ) );

        Assert.Equal( "fail", OwnerManual
            .Answer( "f" )["result"]!.GetValue<string>( ) );

        Assert.Equal( "pass", OwnerManual
            .Answer( "p" )["result"]!.GetValue<string>( ) );

        Assert.Throws<ArgumentException>( ( ) => OwnerManual.Answer( "yes" ) );
    }
}
