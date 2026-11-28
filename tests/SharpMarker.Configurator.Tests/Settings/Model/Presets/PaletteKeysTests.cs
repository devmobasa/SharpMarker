using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Styles;

namespace SharpMarker.Configurator.Tests;

/// <summary>
/// The Quick colours editor names the keys that choose a palette's first eight colours in the overlay, and says when a palette holds more
/// colours than the toolbar shows, as Wayscriber's quick-colour editor does.
/// </summary>
public sealed class PaletteKeysTests
{
    [AvaloniaFact]
    public async Task TheFirstEightChipsNameTheirColourKeys( )
    {
        await PresetsTestHost.Run( host =>
        {
            Assert.Equal( "R", host.Text( KeyLine( 0 ) ) );
            Assert.Equal( "P", host.Text( KeyLine( 5 ) ) );
            Assert.Equal( "Red · shortcut R", ToolTip.GetTip( host.Find<ColorField>( PresetsNames.PaletteColor( 0, 0 ) ) ) );

            return Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task AChipPastTheKeysShowsNoKeyAndAPaletteWithinTheLimitNoWarning( )
    {
        var library = StyleLibrary.BuiltIns with { Palettes = [new( "Ten", [.. Enumerable.Repeat( new Rgba( 0, 128, 128 ), 10 )] )] };
        await PresetsTestHost.Run( host =>
        {
            Assert.Equal( "K", host.Text( KeyLine( 7 ) ) );
            Assert.Equal( "", host.Text( KeyLine( 8 ) ) );
            Assert.False( host.Exists( PresetsNames.PaletteName( 0, PaletteCard.LimitSuffix ) ) );

            return Task.CompletedTask;
        }, library );
    }

    [AvaloniaFact]
    public async Task ARebindingShowsTheNewKeyAndAnUnboundKeyNone( )
    {
        var keybindings = new AppConfig( )
            .Keybindings.SetItem( Id( CommandNames.SetColorRed ), ["Ctrl+Alt+R"] )
            .SetItem( Id( CommandNames.SetColorGreen ), [] );

        var config = new AppConfig { Keybindings = keybindings };
        await PresetsTestHost.Run( host =>
        {
            Assert.Equal( "Ctrl+Alt+R", host.Text( KeyLine( 0 ) ) );
            Assert.Equal( "", host.Text( KeyLine( 1 ) ) );
            Assert.Equal( "Green", ToolTip.GetTip( host.Find<ColorField>( PresetsNames.PaletteColor( 0, 1 ) ) ) );

            return Task.CompletedTask;
        }, initialConfig: config );
    }

    [AvaloniaFact]
    public async Task APaletteLongerThanTheToolbarShowsSaysSo( )
    {
        var library = StyleLibrary.BuiltIns with { Palettes = [new( "Many", [.. Enumerable.Repeat( new Rgba( 0, 128, 128 ), 25 )] )] };
        await PresetsTestHost.Run( host =>
        {
            Assert.Equal( "Only the first 24 colours show on the toolbar and in the radial menu.",
                host.Text( PresetsNames.PaletteName( 0, PaletteCard.LimitSuffix ) ) );

            return Task.CompletedTask;
        }, library );
    }

    private static string KeyLine( int color ) => PresetsNames.PaletteTool( 0, PaletteCard.KeyInfix, color );

    private static CommandId Id( string name )
    {
        var command = CommandSpecifications.All.First( specification => specification.Name == name );

        return command.Id;
    }
}
