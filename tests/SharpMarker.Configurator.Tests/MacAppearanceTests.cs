using Avalonia.Media;
using Avalonia.Platform;

namespace SharpMarker.Configurator.Tests;

public sealed class MacAppearanceTests
{
    [Theory]
    [InlineData( PlatformThemeVariant.Light, 255, 18, 52, 86, "#123456" )]
    [InlineData( PlatformThemeVariant.Dark, 120, 18, 52, 86, "#12345678" )]
    [InlineData( PlatformThemeVariant.Dark, 255, 255, 0, 0, "#FF0000" )]
    public void NativeAccentUsesTheSharedRgbaFormat( PlatformThemeVariant theme, byte alpha, byte red, byte green, byte blue, string expected )
    {
        var values = new PlatformColorValues { ThemeVariant = theme, AccentColor1 = Color.FromArgb( alpha, red, green, blue ) };

        var appearance = CompanionPlatform.Appearance( values );

        Assert.Equal( theme == PlatformThemeVariant.Light, appearance.Light );
        Assert.Equal( expected, appearance.Accent );
    }
}
