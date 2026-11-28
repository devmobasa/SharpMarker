using Avalonia;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class WindowGeometryTests
{
    [Theory]
    [InlineData( -0.25 )]
    [InlineData( 0.25 )]
    public void SubPointFrameAndClientRoundingIsAccepted( double rounding )
    {
        var geometry = Geometry( );
        var rounded = geometry with
        {
            WindowFrame = new( geometry.ScreenFrame.X + rounding, geometry.ScreenFrame.Y + rounding, 800 + rounding, 600 + rounding ),
            ClientSize = new( 800 + rounding, 600 + rounding )
        };

        Assert.Empty( rounded.FindDifferences( DisplayTestHost.External ) );
    }

    [Fact]
    public void IntegerDesktopOriginRoundingIsAcceptedAtNegativeCoordinates( )
    {
        var geometry = Geometry( ) with { Position = new( -799, -201 ) };

        Assert.Empty( geometry.FindDifferences( DisplayTestHost.External ) );
    }

    [Fact]
    public void LargerFrameDifferencesAndStaleScreenDimensionsAreRejected( )
    {
        var geometry = Geometry( ) with
        {
            ScreenFrame = new( -800, -200, 801, 601 ),
            WindowFrame = new( -799, -199, 800, 600 ),
            ClientSize = new( 801, 601 ),
            Position = new( -798, -202 )
        };

        var differences = geometry.FindDifferences( DisplayTestHost.External );
        Assert.Equal( 4, differences.Count );
        Assert.Contains( differences, difference => difference.StartsWith( "screen size: expected " ) );
        Assert.Contains( differences, difference => difference.StartsWith( "native frame: expected " ) );
        Assert.Contains( differences, difference => difference.StartsWith( "client size: expected " ) );
        Assert.Contains( differences, difference => difference.StartsWith( "desktop position: expected " ) );
        Assert.All( differences, difference => Assert.Contains( ", actual ", difference ) );
    }

    [Fact]
    public void IdentityAndScaleRemainExactEvenForSmallDifferences( )
    {
        var geometry = Geometry( ) with { DisplayId = DisplayTestHost.BuiltIn.Id, RenderScaling = 1.0001, BackingScale = 1.0001 };

        var differences = geometry.FindDifferences( DisplayTestHost.External );
        Assert.Equal( 3, differences.Count );
        Assert.Contains( "display ID: expected 20, actual 10", differences );
        Assert.Contains( "render scale: expected 1, actual 1.0001", differences );
        Assert.Contains( "backing scale: expected 1, actual 1.0001", differences );
    }

    private static PreviewWindowGeometry Geometry( ) =>
        new( DisplayTestHost.External.Id, new Rect( -800, -200, 800, 600 ), new Rect( -800, -200, 800, 600 ), new Size( 800, 600 ),
            DisplayTestHost.External.Bounds.Position, 1, 1 );
}
