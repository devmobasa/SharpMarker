using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Domain;
using SharpMarker.Services.Styles;

namespace SharpMarker.Configurator.Tests;

/// <summary>
/// Renders the Presets &amp; colours page and its states: the cards, a colour flyout, saved and empty slots, a delete question, a
/// problem, the style conflict notice, a narrow window, and the Balanced palette form and the palette it adds. With
/// <c>WAYSCRIBER_SCREENSHOT_OUTPUT</c> set, each frame is also saved there.
/// </summary>
public sealed class PresetsScreenshotTests
{
    [AvaloniaTheory]
    [InlineData( "page" )]
    [InlineData( "colour-flyout" )]
    [InlineData( "slots" )]
    [InlineData( "delete-question" )]
    [InlineData( "problem" )]
    [InlineData( "conflict" )]
    [InlineData( "narrow" )]
    [InlineData( "narrow-delete-question" )]
    [InlineData( "balanced-palette" )]
    [InlineData( "balanced-palette-added" )]
    public async Task EachStateRendersTheWholeWindow( string state )
    {
        await PresetsTestHost.Run( async host =>
        {
            await Arrange( host, state );
            await Capture( host, "settings-presets-" + state );
        }, Library( ) );
    }

    private static StyleLibrary Library( )
    {
        var style = new Style( new Rgba( 255, 64, 64 ), 4, null, 1, LineCap.Round, LineJoin.Round );
        var text = new TextStyle( "Sans", 20 );
        var seeded = PresetsTestHost.Seeded( );
        var marker = new ToolPreset( new Guid( "11111111-1111-1111-1111-111111111111" ), "Marker", Tool.Pen, style, text );
        var pointer = new ToolPreset( new Guid( "22222222-2222-2222-2222-222222222222" ), "Pointer", Tool.Arrow, style, text );

        return seeded with { Presets = [.. BuiltInStyles.Presets, marker, pointer] };
    }

    private static async Task Arrange( PresetsTestHost host, string state )
    {
        host.Window.Height = state.StartsWith( "narrow", StringComparison.Ordinal ) ? 1500 : 1900;
        switch ( state )
        {
            case "colour-flyout":
                host.Window.Height = 900;
                var chip = host.Find<ColorField>( PresetsNames.PaletteColor( 0, 1 ) );
                chip.Popup.ShowAt( chip );
                await AboutWindowTests.Settle( );
                host.TypeColor( PresetsNames.PaletteColor( 0, 1 ), "#2a9d8f" );

                break;
            case "slots":
                host.Window.Height = 1100;
                host.Find<Border>( PresetsNames.SlotName( 0, PresetsNames.CardPart ) )
                    .BringIntoView( );

                break;
            case "delete-question" or "narrow-delete-question":
                host.Click( PresetsNames.AddPalette );
                host.Click( PresetsNames.PaletteName( 1, PaletteCard.DeleteSuffix ) );
                host.Click( PresetsNames.PresetName( 1, PresetRow.DeleteSuffix ) );
                host.Click( PresetsNames.SlotName( 1, SlotCard.ClearSuffix ) );

                break;
            case "problem":
                host.Click( PresetsNames.AddPalette );
                host.Type( PresetsNames.PaletteName( 1, PaletteCard.NameSuffix ), "Wayscriber" );
                host.Type( PresetsNames.PresetName( 2, PresetRow.NameSuffix ), "" );

                break;
            case "balanced-palette" or "balanced-palette-added":
                host.Window.Height = 1100;
                host.Click( PresetsNames.BalancedPalette );
                host.Find<NumericUpDown>( PresetsNames.BalancedPalette + BalancedPaletteForm.CountSuffix ).Value = 10;
                if ( state.EndsWith( "added", StringComparison.Ordinal ) )
                {
                    host.Click( PresetsNames.BalancedPalette + BalancedPaletteForm.AddSuffix );
                }

                break;
            case "conflict":
                host.Window.Height = 900;
                host.Type( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ), "Team colours" );
                Assert.True( host.Store.Save( host.Library with { Palettes = [host.Library.Palettes[0] with { Name = "Theirs" }] } ).Success );
                host.Click( EditorNames.Save );
                await host.UntilIdleAsync( ( ) => host.Styles.SaveConflict );

                break;
        }

        if ( state.StartsWith( "narrow", StringComparison.Ordinal ) )
        {
            host.Window.Width = host.Window.MinWidth;
        }
    }

    private static async Task Capture( PresetsTestHost host, string name )
    {
        await ScreenshotScales.CaptureAll( host.Window, name );
    }
}
