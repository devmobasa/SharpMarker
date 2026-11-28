using SharpMarker.Domain;

namespace SharpMarker.Domain.Tests;

public sealed class ChromeAccentTests
{
    [Theory]
    [InlineData( false, 22, 25, 32 )]
    [InlineData( true, 250, 250, 252 )]
    public void InsufficientContrastAndTransparencyFallBackToTheDefault( bool light, byte red, byte green, byte blue )
    {
        var panel = new Rgba( red, green, blue );
        var fallback = ChromeAccent.Derive( panel, panel, new( 53, 132, 228 ), light );
        Assert.Equal( new Rgba( 53, 132, 228 ), fallback.Accent );
        Assert.True( ChromeAccent.Contrast( fallback.Accent, panel ) >= 3 );
        var transparent = ChromeAccent.Derive( new( 200, 0, 0, 128 ), panel, new( 53, 132, 228 ), light );
        Assert.Equal( fallback, transparent );
    }

    [Theory]
    [InlineData( false, 255, 230, 0 )]
    [InlineData( true, 120, 30, 180 )]
    public void AccentTextChoosesTheMoreReadableColourAndRolesKeepTheHue( bool light, byte red, byte green, byte blue )
    {
        var panel = light ? new Rgba( 250, 250, 252 ) : new Rgba( 22, 25, 32 );
        var accent = new Rgba( red, green, blue );
        var roles = ChromeAccent.Derive( accent, panel, new( 53, 132, 228 ), light );
        Assert.Equal( accent, roles.Accent );
        Assert.True( ChromeAccent.Contrast( roles.Text, accent ) >= 4.5 );
        Assert.InRange( Math.Abs( Oklch.FromRgba( roles.Link ).Hue - Oklch.FromRgba( accent ).Hue ), 0, 5 );
        Assert.NotEqual( roles.Pressed, roles.Checked );
    }
}
