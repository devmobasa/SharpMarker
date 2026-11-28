using SharpMarker.Services;
using SharpMarker.Services.Processes;

namespace SharpMarker.Services.Tests;

public sealed class ActiveOutputLocatorTests
{
    [Theory]
    [InlineData( "[{\"name\":\"TEST\",\"focused\":true}]", "TEST" )]
    [InlineData( "[{\"name\":\"A\",\"focused\":false},{\"name\":\"B\",\"focused\":true}]", "B" )]
    [InlineData( "[{\"name\":\"A\",\"focused\":true},{\"name\":\"B\",\"focused\":true}]", null )]
    [InlineData( "[{\"name\":\"A\"}]", null )]
    public void HyprlandAndSwayRequireOneExplicitFocusedOutput( string json, string? expected ) =>
        Assert.Equal( expected, ActiveOutputLocator.FocusedName( json ) );
}
