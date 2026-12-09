using SharpMarker.Services;
using SharpMarker.Services.Processes;

namespace SharpMarker.Services.Tests;

public sealed class ActiveOutputLocatorTests
{
    [Theory]
    [InlineData( """{"x":-1400,"y":32.5}""", true )]
    [InlineData( """{"x":-1400}""", false )]
    [InlineData( """{"x":"-1400","y":32.5}""", false )]
    [InlineData( "not JSON", false )]
    public void TheHyprlandPointerUsesLogicalDesktopCoordinates( string json, bool valid )
    {
        var point = ActiveOutputLocator.PointerPosition( json );

        Assert.Equal( valid ? new SharpMarker.Domain.Point2( -1400, 32.5f ) : null, point );
    }

    [Theory]
    [InlineData( "[{\"name\":\"TEST\",\"focused\":true}]", "TEST" )]
    [InlineData( "[{\"name\":\"A\",\"focused\":false},{\"name\":\"B\",\"focused\":true}]", "B" )]
    [InlineData( "[{\"name\":\"A\",\"focused\":true},{\"name\":\"B\",\"focused\":true}]", null )]
    [InlineData( "[{\"name\":\"A\"}]", null )]
    public void HyprlandAndSwayRequireOneExplicitFocusedOutput( string json, string? expected ) =>
        Assert.Equal( expected, ActiveOutputLocator.FocusedName( json ) );
}
