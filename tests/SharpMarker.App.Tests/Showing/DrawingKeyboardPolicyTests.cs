namespace SharpMarker.App.Tests;

public sealed class DrawingKeyboardPolicyTests
{
    [Theory]
    [InlineData( null, null, false )]
    [InlineData( "", "", false )]
    [InlineData( null, "/private/sway.sock", true )]
    [InlineData( "hyprland-instance", "/private/sway.sock", false )]
    [InlineData( "hyprland-instance", null, false )]
    public void OnlySwayWithoutAHyprlandIdentityUsesThePointerHeldClaim( string? hyprland, string? sway, bool expected )
    {
        Assert.Equal( expected, DrawingKeyboardPolicy.IsSway( key => key == "SWAYSOCK" ? sway : hyprland ) );
    }
}
