using SharpMarker.Config;
using SharpMarker.Services.Portals;
using SharpMarker.TestSupport;
using Tmds.DBus.Protocol;

namespace SharpMarker.Services.Tests;

public sealed partial class PortalMotionPreferenceTests
{
    [Theory( Timeout = 10_000 )]
    [InlineData( 0u, false )]
    [InlineData( 1u, false )]
    [InlineData( 2u, true )]
    [InlineData( 7u, false )]
    public async Task AppearanceReadsThePortalTupleAndAutoHonoursItsLightAndMotionPreferences( uint scheme, bool light )
    {
        using var bus = PrivateBus.Start( );
        var settings = new Dictionary<(string, string), object>
        {
            [(Appearance, "color-scheme")] = scheme,
            [(Appearance, "accent-color")] = VariantValue.Struct( 0.5d, 0.25d, 1d ),
            [(Appearance, "reduced-motion")] = 1u
        };
        using var portal = await StandInSettingsPortal.StartAsync( bus.Address, settings );
        var appearance = await PortalMotionPreference.ReadAppearanceAsync( bus.Address, TestContext.Current.CancellationToken );
        Assert.Equal( light, appearance.Light );
        Assert.Equal( "#8040FF", appearance.Accent );
        var config = appearance.Apply( new( ) );
        Assert.Equal( light, config.Ui.LightChrome );
        Assert.True( config.Ui.MotionReduced );
        Assert.False( (config.Ui with { ReducedMotion = ReducedMotion.Off }).MotionReduced );
        Assert.False( (config.Ui with { Theme = UiTheme.Dark }).LightChrome );
    }

    [Theory( Timeout = 10_000 )]
    [InlineData( -0.1 )]
    [InlineData( 1.1 )]
    [InlineData( double.NaN )]
    public async Task InvalidDesktopAccentsAreUnset( double channel )
    {
        using var bus = PrivateBus.Start( );
        var settings = new Dictionary<(string, string), object> { [(Appearance, "accent-color")] = VariantValue.Struct( channel, 0.5d, 0.5d ) };
        using var portal = await StandInSettingsPortal.StartAsync( bus.Address, settings );
        var appearance = await PortalMotionPreference.ReadAppearanceAsync( bus.Address, TestContext.Current.CancellationToken );
        Assert.Null( appearance.Accent );
        Assert.False( appearance.Light );
    }
}
