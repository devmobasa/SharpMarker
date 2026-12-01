using System.Collections.Immutable;
using System.Text;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Styles;

namespace SharpMarker.Configurator.Tests;

public sealed partial class SettingsEnglishGoldenTests
{
    [AvaloniaFact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task PresetAndDocumentEnglishRemainsUnchanged( )
    {
        var rows = new StringBuilder( );
        await PresetQuestions( rows );
        await PresetProblems( rows );
        await ControlStates( rows );
        await DocumentFailures( rows );
        Verify( rows.ToString( ) );
    }

    private static async Task PresetQuestions( StringBuilder rows )
    {
        var seed = PresetsTestHost.Seeded( );
        seed = seed with { Presets = seed.Presets.Add( seed.Presets[0] with { Id = Guid.NewGuid( ), Name = "Saved name" } ) };
        await PresetsTestHost.Run( host =>
        {
            ExtraPage( rows, "Saved slots and named presets", host.Window, host.Paths );
            host.Click( PresetsNames.PresetName( 1, PresetRow.DeleteSuffix ) );
            ExtraPage( rows, "Named preset delete question", host.Window, host.Paths );
            host.Click( PresetsNames.PresetName( 1, PresetRow.DeleteSuffix ) + ConfirmAction.CancelSuffix );
            host.Click( PresetsNames.AddPalette );
            host.Type( PresetsNames.PaletteName( 2, PaletteCard.NameSuffix ), "" );
            host.Click( PresetsNames.PaletteName( 2, PaletteCard.DeleteSuffix ) );
            ExtraPage( rows, "Unnamed palette delete question", host.Window, host.Paths );
            host.Click( PresetsNames.PaletteName( 2, PaletteCard.DeleteSuffix ) + ConfirmAction.CancelSuffix );
            host.Click( EditorNames.ResetPage( "presets" ) );
            ExtraPage( rows, "Preset reset question", host.Window, host.Paths );

            return Task.CompletedTask;
        }, seed );
    }

    private static async Task PresetProblems( StringBuilder rows )
    {
        await PresetsTestHost.Run( host =>
        {
            var seed = host.Library;
            var palette = seed.Palettes[0];
            var preset = seed.Presets[0];
            var slots = PresetsTestHost.Seeded( ).Slots;
            var slot = slots[1]!;
            var cases = new (string Name, StyleLibrary Library)[]
            {
                ("No palette", seed with { Palettes = [] }),
                ("No preset", seed with { Presets = [] }),
                ("No colours", seed with { Palettes = [palette with { Colors = [] }] }),
                ("Too many colours", seed with
                {
                    Palettes = [palette with { Colors = Enumerable.Repeat( palette.Colors[0], StyleLibraryLimits.MaximumColors + 1 ).ToImmutableArray( ) }]
                }),
                ("Long palette name", seed with { Palettes = [palette with { Name = new string( 'x', StyleLibraryLimits.MaximumNameLength + 1 ) }] }),
                ("Control in name", seed with { Presets = [preset with { Name = "Bad\tname" }] }),
                ("Duplicate names", seed with { Presets = [preset, preset] }),
                ("Invalid slot count", seed with { Slots = [] }),
                ("Invalid polygon defaults", seed with
                {
                    Slots = slots.SetItem( 1, slot with { Polygon = new PolygonGenerator( PolygonGeneratorKind.Regular, 2 ) } )
                }),
                ("Invalid tool snapshot", seed with { Slots = slots.SetItem( 1, slot with { Text = slot.Text with { Size = 4 } } ) })
            };

            foreach ( var (name, library) in cases )
            {
                host.Styles.Update( _ => library );
                host.Window.Rebuild( );
                EditorTests.SelectSection( host.Window, ConfiguratorSections.Presets );
                ExtraPage( rows, name, host.Window, host.Paths );
                Capture( rows, name + " footer", host.Window, host.Paths.StateDirectory );
            }

            return Task.CompletedTask;
        } );
    }

    private static async Task ControlStates( StringBuilder rows )
    {
        await SettingsWindowTests.With( ( window, document, paths ) =>
        {
            document.Update( config => config with { Drawing = config.Drawing with { FontCycle = [] } } );
            window.Rebuild( );
            EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
            ExtraPage( rows, "Empty font cycle", window, paths );
            FontPopoverTests.ChooseTyped( window, "drawing_fontFamily", "Missing golden font" );
            ExtraPage( rows, "Missing font", window, paths );
            EditorTests.SelectSection( window, "capture" );
            ExtraPage( rows, "Folder and filename editors", window, paths );
            EditorTests.SelectSection( window, SettingsCatalogNames.Toolbar );
            ExtraPage( rows, "Slider units and named stops", window, paths );

            return Task.CompletedTask;
        } );
    }

    private static async Task DocumentFailures( StringBuilder rows )
    {
        foreach ( var raw in new[] { "{broken", "{\"schemaVersion\":999}", "{\"drawing\":{\"defaultThickness\":\"bad\"}}" } )
        {
            await SettingsWindowTests.With( async ( window, document, paths ) =>
            {
                Directory.CreateDirectory( Path.GetDirectoryName( paths.Config )! );
                File.WriteAllText( paths.Config, raw );
                await document.ReloadAsync( discard: true );
                window.Rebuild( );
                Capture( rows, "Configuration load " + raw, window, paths.StateDirectory );
                document.Update( config => config with { Drawing = config.Drawing with { DefaultThickness = 18 } } );
                await document.SaveAsync( );
                window.Rebuild( );
                Capture( rows, "Configuration save " + raw, window, paths.StateDirectory );
                File.Delete( paths.Config );
                await document.ReloadAsync( discard: true );
            } );
        }

        foreach ( var raw in new[] { "{broken", "{\"schemaVersion\":999}" } )
        {
            await PresetsTestHost.Run( async host =>
            {
                Capture( rows, "Style library load " + raw, host.Window, host.Paths.StateDirectory );
                host.Styles.Update( StyleEdits.AddPalette );
                await host.Styles.SaveAsync( );
                host.Window.Rebuild( );
                Capture( rows, "Style library save " + raw, host.Window, host.Paths.StateDirectory );
            }, rawStyles: raw );
        }
    }
}
