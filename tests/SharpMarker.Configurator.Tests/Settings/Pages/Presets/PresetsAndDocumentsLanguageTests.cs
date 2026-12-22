using System.Collections.Immutable;
using System.Globalization;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Styles;
using static SharpMarker.Configurator.Tests.SelectedTextAssertions;

namespace SharpMarker.Configurator.Tests;

/// <summary>Exercises selected text through the real preset, document and field owners, including accessibility and stable identities.</summary>
public sealed partial class PresetsAndDocumentsLanguageTests
{
    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    [InlineData( null )]
    public async Task AutomationPeersKeepIdentitiesWhileNamesAndHelpFollowTheSelectedText( bool? pseudo )
    {
        var text = ConfiguratorTestText.ForScenario( pseudo );
        await PresetsTestHost.Run( host =>
        {
            var field = host.Find<TextBox>( "preset_0_name" );
            var peer = ControlAutomationPeer.CreatePeerForElement( field )!;
            Assert.Equal( "preset_0_name", peer.GetAutomationId( ) );
            var expectedName = pseudo switch
            {
                null => "预设名称，1",
                true => "[!! [!! Preset name !!], 1 !!]",
                false => "Preset name, 1"
            };
            Assert.Equal( expectedName, peer.GetName( ) );
            host.Type( "preset_0_name", "" );
            var expectedHelp = pseudo switch
            {
                null => "请填写名称。",
                true => "[!! Give it a name. !!]",
                false => "Give it a name."
            };
            Assert.Equal( expectedHelp, peer.GetHelpText( ) );
            Assert.Equal( "preset_0_name", peer.GetAutomationId( ) );

            return Task.CompletedTask;
        }, text: text );
    }

    [AvaloniaFact]
    public async Task PresetEditorsQuestionsAndValidationUseSelectedTextAndStableIds( )
    {
        var text = ConfiguratorTestText.Pseudo( );
        await PresetsTestHost.Run( host =>
        {
            AssertSelected( host.Window, host );
            var nameId = PresetsNames.PresetName( 0, PresetRow.NameSuffix );
            Assert.Equal( "preset_0_name", nameId );
            Assert.Equal( "[!! [!! Preset name !!], 1 !!]", AutomationProperties.GetName( host.Find<TextBox>( nameId ) ) );
            Assert.Equal( nameId, host.Find<TextBox>( nameId ).Name );
            host.Type( nameId, "" );
            Assert.Contains( "[!! Give it a name. !!]", Labels( host.Window ) );
            Assert.Equal( "[!! Give it a name. !!]", AutomationProperties.GetHelpText( host.Find<TextBox>( nameId ) ) );
            AssertSelected( host.Window, host );
            host.Type( nameId, "Saved name" );

            host.Click( PresetsNames.AddPalette );
            var paletteName = PresetsNames.PaletteName( 2, PaletteCard.NameSuffix );
            Assert.Equal( "Palette 1", host.Find<TextBox>( paletteName ).Text );
            host.Click( PresetsNames.PaletteName( 1, PaletteCard.DeleteSuffix ) );
            AssertSelected( host.Window, host );
            host.Click( PresetsNames.PaletteName( 1, PaletteCard.DeleteSuffix ) + ConfirmAction.CancelSuffix );
            host.Click( PresetsNames.SlotName( 1, SlotCard.ClearSuffix ) );
            AssertSelected( host.Window, host );
            host.Click( PresetsNames.SlotName( 1, SlotCard.ClearSuffix ) + ConfirmAction.CancelSuffix );
            host.Click( PresetsNames.RestorePalettes );
            AssertSelected( host.Window, host );
            host.Click( PresetsNames.RestorePalettes + ConfirmAction.CancelSuffix );
            host.Click( EditorNames.ResetPage( "presets" ) );
            AssertSelected( host.Window, host );

            var seed = host.Library;
            foreach ( var library in InvalidLibraries( seed ) )
            {
                host.Styles.Update( _ => library );
                host.Window.Rebuild( );
                EditorTests.SelectSection( host.Window, ConfiguratorSections.Presets );
                AssertSelected( host.Window, host );
            }

            return Task.CompletedTask;
        }, PresetsTestHost.Seeded( ), text: text );
    }

    [AvaloniaFact]
    public async Task PresetColourFlyoutUsesSelectedValidationAndKeepsItsStableParts( )
    {
        await PresetsTestHost.Run( host =>
        {
            var id = PresetsNames.PaletteColor( 0, 0 );
            var field = host.Find<ColorField>( id );
            Assert.Equal( "[!! [!! [!! Red !!], Wayscriber !!], #ff4040 !!]", AutomationProperties.GetName( field ) );
            Assert.Equal( id + "_hex", field.HexBox.Name );
            field.Popup.ShowAt( field );
            host.Window.UpdateLayout( );
            SettingsWindowTests.Type( field.HexBox, "#12" );
            AssertSelected( ( Control ) field.Popup.Content!, host );
            Assert.Equal( "[!! Red !!]", AutomationProperties.GetName( field.Swatches[0] ) );
            Assert.Contains( "[!! Use #rrggbb or #rrggbbaa. !!]", Labels( ( Control ) field.Popup.Content! ) );
            field.Close( );

            return Task.CompletedTask;
        }, PresetsTestHost.Seeded( ), text: ConfiguratorTestText.Pseudo( ) );
    }

    [AvaloniaFact]
    public async Task FailedAndPartialSavesKeepDraftsAndUseSelectedFooterMessages( )
    {
        await PresetsTestHost.Run( async host =>
        {
            Directory.CreateDirectory( host.Paths.Config );
            host.Document.Update( config => config with { Drawing = config.Drawing with { DefaultThickness = 18 } } );
            host.Click( EditorNames.Save );
            await host.UntilIdleAsync( ( ) => host.Document.StatusInfo.Kind == DocumentStatusKind.SaveFailed );
            AssertSelected( host.Window, host );
            Assert.Contains( Labels( host.Window ), value => value.Contains( "[!! Save failed:", StringComparison.Ordinal ) );
            Assert.Equal( 18, host.Document.Config.Drawing.DefaultThickness );
            Assert.True( host.Document.Dirty );
            Directory.Delete( host.Paths.Config );
            Assert.True( await host.Document.SaveAsync( ) );

            host.Type( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ), "Saved draft" );
            host.Document.Update( config => config with { Drawing = config.Drawing with { DefaultThickness = 19 } } );
            Assert.True( host.Store.Save( host.Library with { Palettes = [host.Library.Palettes[0] with { Name = "External name" }] } ).Success );
            host.Click( EditorNames.Save );
            await host.UntilIdleAsync( ( ) => host.Styles.SaveConflict );
            Assert.False( host.Document.Dirty );
            Assert.True( host.Styles.Dirty );
            Assert.Equal( "Saved draft", host.Library.Palettes[0].Name );
            AssertSelected( host.Window, host );
        }, PresetsTestHost.Seeded( ), text: ConfiguratorTestText.Pseudo( ) );
    }

    [AvaloniaTheory]
    [InlineData( "{broken", DocumentStatusKind.ReadFailed )]
    [InlineData( "{\"schemaVersion\":999}", DocumentStatusKind.UnsupportedSchema )]
    [InlineData( "{\"drawing\":{\"defaultThickness\":\"bad\"}}", DocumentStatusKind.LoadedWithIssues )]
    public async Task ConfigurationReadAndWriteFailuresUseSelectedFooterText( string raw, DocumentStatusKind kind )
    {
        await PresetsTestHost.Run( async host =>
        {
            Directory.CreateDirectory( Path.GetDirectoryName( host.Paths.Config )! );
            File.WriteAllText( host.Paths.Config, raw );
            await host.Document.ReloadAsync( discard: true );
            Assert.Equal( kind, host.Document.StatusInfo.Kind );
            host.Window.Rebuild( );
            AssertSelected( host.Window, host );
            host.Document.Update( config => config with { Drawing = config.Drawing with { DefaultThickness = 18 } } );
            await host.Document.SaveAsync( );
            host.Window.Rebuild( );
            AssertSelected( host.Window, host );
        }, text: ConfiguratorTestText.Pseudo( ) );
    }

    [AvaloniaTheory]
    [InlineData( "{broken" )]
    [InlineData( "{\"schemaVersion\":999}" )]
    public async Task StyleReadAndWriteRefusalsUseSelectedText( string raw )
    {
        await PresetsTestHost.Run( async host =>
        {
            AssertSelected( host.Window, host );
            host.Styles.Update( StyleEdits.AddPalette );
            Assert.False( await host.Styles.SaveAsync( ) );
            host.Window.Rebuild( );
            AssertSelected( host.Window, host );
        }, rawStyles: raw, text: ConfiguratorTestText.Pseudo( ) );
    }

    [AvaloniaFact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task FontListPathAndSliderEditorsUseSelectedNamesAndReadouts( )
    {
        await SettingsWindowTests.WithText( ConfiguratorTestText.Pseudo( ), ( window, document, paths ) =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
            FontPopoverTests.ChooseTyped( window, "drawing_fontFamily", "Missing face" );
            var fontIssue = AboutWindowTests.Find<TextBlock>( window, "drawing_fontFamily_issue" );
            Assert.Equal( "[!! Font unavailable on this machine; a fallback is used. !!]", fontIssue.Text );
            var list = AboutWindowTests.Find<ListEditor>( window, "drawing_fontCycle_list" );
            Assert.Equal( "[!! Move Sans up !!]", AutomationProperties.GetName( list.Find( ListEditor.UpInfix, 0 )! ) );

            EditorTests.SelectSection( window, "capture" );
            var path = AboutWindowTests.Find<Button>( window, "capture_screenshotDirectory_browse" );
            Assert.Equal( "[!! Browse… !!]", path.Content );
            Selected( AutomationProperties.GetName( path ) );
            EditorTests.SelectSection( window, ConfiguratorSections.Presets );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, EditorNames.ResetAll ) );
            Selected( AboutWindowTests.Find<TextBlock>( window, EditorNames.ResetAll + ResetPrompt.QuestionSuffix ).Text );

            return Task.CompletedTask;
        } );
    }

    internal static IEnumerable<StyleLibrary> InvalidLibraries( StyleLibrary seed )
    {
        yield return seed with { Palettes = [] };
        yield return seed with { Presets = [] };
        yield return seed with { Palettes = [seed.Palettes[0] with { Colors = [] }] };
        yield return seed with
        {
            Palettes = [seed.Palettes[0] with { Colors = Enumerable.Repeat( default( Rgba ), StyleLibraryLimits.MaximumColors + 1 ).ToImmutableArray( ) }]
        };
        yield return seed with { Presets = [seed.Presets[0] with { Name = new string( 'x', StyleLibraryLimits.MaximumNameLength + 1 ) }] };
        yield return seed with { Presets = [seed.Presets[0] with { Name = "Bad\tname" }] };
        yield return seed with { Presets = [seed.Presets[0], seed.Presets[0]] };
        yield return seed with { Slots = [] };
        var slot = seed.Slots[1]!;
        yield return seed with { Slots = seed.Slots.SetItem( 1, slot with { Text = slot.Text with { Size = 4 } } ) };
        yield return seed with
        {
            Slots = seed.Slots.SetItem( 1, slot with { Polygon = new PolygonGenerator( PolygonGeneratorKind.Regular, 2 ) } )
        };
    }

    /// <summary>Saved names, file names, colour keys and numeric sidebar counts stay invariant; language-bearing captions use selected text.</summary>
    private static void AssertSelected( Control root, PresetsTestHost host )
    {
        var persisted = host.Library.Palettes.Select( palette => palette.Name )
            .Concat( host.Library.Palettes.SelectMany( palette => palette.Labels ?? [] ) )
            .Concat( host.Library.Presets.Select( preset => preset.Name ) )
            .Concat( ColourKeys( ) )
            .Append( BuildInfo.ProductName )
            .Append( host.Paths.Config )
            .Append( "English" )
            .ToHashSet( StringComparer.Ordinal );

        var captions = Labels( root ).Where( value => !persisted.Contains( value ) && ColorText.Parse( value ) is null && !IsInvariantCount( value ) );
        Assert.All( captions, Selected );
    }

    private static bool IsInvariantCount( string value ) => uint.TryParse( value, NumberStyles.None, CultureInfo.InvariantCulture, out _ );

    private static IEnumerable<string> ColourKeys( ) => CommandSpecifications
        .All.Where( command => QuickColorKeys.Commands.Contains( command.Name ) )
        .SelectMany( command => command.DefaultBindings );

}
