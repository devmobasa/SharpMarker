using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SharpMarker.Config;
using SharpMarker.Services.Styles;

namespace SharpMarker.Configurator.Tests;

/// <summary>The style library beside the settings in one window: the save bar, discard, close protection and the section launch.</summary>
public sealed class PresetsWindowTests
{
    private static ConfigurationStore ConfigStore( PresetsTestHost host ) => new( host.Paths );

    private static string State( PresetsTestHost host ) => host.Text( EditorNames.SaveState );

    [AvaloniaFact]
    public async Task EditsToTheStyleLibraryAloneMakeTheWindowUnsavedAndOfferSaveAndDiscard( )
    {
        await PresetsTestHost.Run( host =>
        {
            Assert.Equal( ConfiguratorText.English.Editor.Saved, State( host ) );
            Assert.False( host.Find<Button>( EditorNames.Save ).IsVisible );

            host.Type( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ), "Edited" );

            Assert.False( host.Document.Dirty );
            Assert.True( host.Styles.Dirty );
            Assert.Equal( ConfiguratorText.English.Editor.Unsaved, State( host ) );
            Assert.True( host.Find<Button>( EditorNames.Save ).IsVisible );
            Assert.True( host.Find<Button>( EditorNames.Discard ).IsVisible );
            Assert.False( host.Find<Button>( EditorNames.Reload ).IsVisible );

            host.Type( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ), "Wayscriber" );

            Assert.Equal( ConfiguratorText.English.Editor.Saved, State( host ) );

            return Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task SaveWritesTheSettingsAndTheStyleLibraryAndNothingWhenOnlyOneChanged( )
    {
        await PresetsTestHost.Run( async host =>
        {
            host.Type( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ), "Edited" );
            host.Click( EditorNames.Save );
            await host.UntilIdleAsync( ( ) => !host.Styles.Dirty );

            Assert.Equal( "Edited", host.Store.Load( )
                .Value!.Palettes[0].Name );

            Assert.False( File.Exists( host.Paths.Config ) );

            host.Document.Update( config => config with { Drawing = config.Drawing with { DefaultThickness = 17 } } );
            host.Type( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ), "Edited twice" );
            host.Click( EditorNames.Save );
            await host.UntilIdleAsync( ( ) => !host.Styles.Dirty && !host.Document.Dirty );

            Assert.Equal( 17, ConfigStore( host )
                .Load( )
                .Config.Drawing.DefaultThickness );

            Assert.Equal( "Edited twice", host.Store.Load( )
                .Value!.Palettes[0].Name );

            Assert.Equal( ConfiguratorText.English.Editor.Saved, State( host ) );
        } );
    }

    [AvaloniaFact]
    public async Task CtrlSSavesAStyleOnlyEdit( )
    {
        await PresetsTestHost.Run( async host =>
        {
            host.Type( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ), "Edited" );
            Assert.False( host.Document.Dirty );

            host.Window.KeyPress( Key.S, RawInputModifiers.Control, PhysicalKey.S, null );
            await host.UntilIdleAsync( ( ) => !host.Styles.Dirty );

            Assert.Equal( "Edited", host.Store.Load( )
                .Value!.Palettes[0].Name );
        } );
    }

    [AvaloniaFact]
    public async Task DiscardBringsBackBothDocumentsAndTheirPages( )
    {
        await PresetsTestHost.Run( async host =>
        {
            host.Type( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ), "Edited" );
            host.Document.Update( config => config with { Drawing = config.Drawing with { DefaultThickness = 17 } } );
            host.Click( EditorNames.Discard );
            host.Click( EditorNames.Discard + ConfirmAction.ConfirmSuffix );
            await host.UntilIdleAsync( ( ) => host.Find<TextBox>( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ) ).Text == "Wayscriber" );

            Assert.Equal( "Wayscriber", host.Library.Palettes[0].Name );
            Assert.Equal( "Wayscriber", host.Find<TextBox>( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ) ).Text );
            Assert.Equal( new AppConfig( ).Drawing.DefaultThickness, host.Document.Config.Drawing.DefaultThickness );
        } );
    }

    [AvaloniaFact]
    public async Task ReloadReadsBothFilesAgainAndShowsWhatAnotherProgramSaved( )
    {
        await PresetsTestHost.Run( async host =>
        {
            var other = host.Library with { Palettes = [host.Library.Palettes[0] with { Name = "Elsewhere" }] };
            Assert.True( host.Store.Save( other ).Success );

            host.Click( EditorNames.Reload );
            await host.UntilIdleAsync( ( ) => host.Library.Palettes[0].Name == "Elsewhere" );

            Assert.Equal( "Elsewhere", host.Find<TextBox>( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ) ).Text );
            Assert.False( host.Styles.Dirty );
        } );
    }

    [AvaloniaFact]
    public async Task ClosingWithOnlyStyleEditsAsksAndSaveAndCloseWritesThem( )
    {
        await PresetsTestHost.Run( async host =>
        {
            host.Type( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ), "Kept" );
            host.Window.Close( );

            Assert.True( host.Window.IsVisible );
            var buttons = host
                .Window.GetVisualDescendants( )
                .OfType<Button>( )
                .Where( button => button.IsVisible )
                .ToArray( );

            Assert.Contains( buttons, button => Equals( button.Content, "Discard and close" ) );
            Assert.Contains( buttons, button => Equals( button.Content, "Continue editing" ) );
            Assert.Contains( "Save before closing?", host.Text( EditorNames.SaveNotice ) );

            AboutWindowTests.Click( AboutWindowTests.Find<Button>( host.Window, EditorNames.SaveAndClose ) );
            await PresetsTestHost.UntilAsync( ( ) => !host.Window.IsVisible );

            Assert.Equal( "Kept", host.Store.Load( )
                .Value!.Palettes[0].Name );
        } );
    }

    [AvaloniaFact]
    public async Task DiscardAndCloseLeavesTheStyleFileAlone( )
    {
        await PresetsTestHost.Run( host =>
        {
            host.Type( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ), "Gone" );
            host.Window.Close( );
            var discard = host
                .Window.GetVisualDescendants( )
                .OfType<Button>( )
                .Single( button => button is { IsVisible: true, Content: "Discard and close" } );

            AboutWindowTests.Click( discard );

            Assert.False( host.Window.IsVisible );
            Assert.False( File.Exists( host.Paths.Styles ) );

            return Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task TheSectionLaunchOpensThePresetsPage( )
    {
        await PresetsTestHost.Run( host =>
        {
            Assert.Equal( "Presets & colours", host.Text( EditorNames.PageTitle ) );
            Assert.True( host.Exists( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ) ) );

            return Task.CompletedTask;
        }, section: ConfiguratorSections.Presets );
    }

    [AvaloniaFact]
    public async Task TheDrawingGroupIncludesTabletPresetsAndBoardsInTheSidebar( )
    {
        await PresetsTestHost.Run( host =>
        {
            var items = EditorTests
                .Sections( host.Window )
                .Items.OfType<ListBoxItem>( )
                .Where( item => item.Tag is string )
                .ToArray( );

            var drawing = Array.FindIndex( items, item => Equals( item.Tag, "drawing" ) );
            Assert.Equal( ["General", "Tablet and touch", "Presets & colours", "Boards"], items[drawing..(drawing + 4)].Select( item => item.Content ) );

            return Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public void TheSectionIsAcceptedAndNamedByTheCompanionAndTheOverlayCommand( )
    {
        Assert.True( ConfiguratorSections.IsValid( "presets" ) );
        Assert.Equal( "presets", ConfiguratorSections.Presets );
        var command = CommandSpecifications.All.Single( specification => specification.Name == CommandNames.OpenConfiguratorPresets );
        Assert.Equal( ("app.open-configurator-presets", "Edit presets & colours…"), (command.Id.Value, command.Label) );
        Assert.Empty( command.DefaultBindings );
    }

    [AvaloniaFact]
    public async Task APaletteIsFoundBySearchAndOpensItsCard( )
    {
        await PresetsTestHost.Run( host =>
        {
            host.Type( EditorNames.SettingsSearch, "wayscriber" );
            var result = host.Find<Button>( SearchResultsView.ResultName( SearchKind.Palette, ConfiguratorSections.Presets,
                PresetsNames.Key( PresetsNames.PalettePrefix, 0 ) ) );
            Assert.Equal( "Wayscriber, Presets & colours", Avalonia.Automation.AutomationProperties.GetName( result ) );

            AboutWindowTests.Click( result );

            Assert.Equal( "Presets & colours", host.Text( EditorNames.PageTitle ) );
            Assert.Equal( "wayscriber", host.Find<TextBox>( EditorNames.SettingsSearch ).Text );

            return Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task ASlotIsFoundBySearchByItsSummary( )
    {
        await PresetsTestHost.Run( host =>
        {
            host.Type( EditorNames.SettingsSearch, "slot 2 pen" );

            Assert.True( host.Exists( SearchResultsView.ResultName( SearchKind.Slot, ConfiguratorSections.Presets,
                PresetsNames.Key( PresetsNames.SlotPrefix, 1 ) ) ) );
            Assert.False( host.Exists( SearchResultsView.ResultName( SearchKind.Slot, ConfiguratorSections.Presets,
                PresetsNames.Key( PresetsNames.SlotPrefix, 0 ) ) ) );

            host.Type( EditorNames.SettingsSearch, "slot empty" );

            Assert.True( host.Exists( SearchResultsView.ResultName( SearchKind.Slot, ConfiguratorSections.Presets,
                PresetsNames.Key( PresetsNames.SlotPrefix, 0 ) ) ) );
            Assert.False( host.Exists( SearchResultsView.ResultName( SearchKind.Slot, ConfiguratorSections.Presets,
                PresetsNames.Key( PresetsNames.SlotPrefix, 1 ) ) ) );

            return Task.CompletedTask;
        }, PresetsTestHost.Seeded( ) );
    }

    [AvaloniaFact]
    public async Task ANamedPresetIsFoundBySearchAndTheSectionByItsTitle( )
    {
        await PresetsTestHost.Run( host =>
        {
            host.Type( EditorNames.SettingsSearch, "highlighter" );

            Assert.True( host.Exists( SearchResultsView.ResultName( SearchKind.Preset, ConfiguratorSections.Presets,
                PresetsNames.Key( PresetsNames.PresetPrefix, 0 ) ) ) );

            host.Type( EditorNames.SettingsSearch, "colours" );

            Assert.True( host.Exists( SearchResultsView.ResultPrefix + ConfiguratorSections.Presets ) );

            return Task.CompletedTask;
        } );
    }

    /// <summary>
    /// A palette card's name box reports its text a moment after the card is built. A reload that takes a renamed palette from the style
    /// library file retires the card before that report runs, and it runs before the window has rebuilt: it must not write the old name
    /// back over what the file holds.
    /// </summary>
    [AvaloniaFact]
    public async Task APaletteCardRetiredByAStyleReloadCannotWriteItsNameBack( )
    {
        await PresetsTestHost.Run( async host =>
        {
            var palettes = host.Library.Palettes;
            var renamed = host.Library with { Palettes = palettes.SetItem( 0, palettes[0] with { Name = "Lagoon" } ) };
            Assert.True( host.Store.Save( renamed ).Success );

            // The card is built holding the loaded name, and its name box still owes its report while the file is read again.
            host.Window.Rebuild( );
            var reload = host.Styles.ReloadAsync( );
            Assert.True( SpinWait.SpinUntil( ( ) => reload.IsCompleted, TimeSpan.FromSeconds( 30 ) ) );
            Assert.True( await reload );
            Dispatcher.UIThread.RunJobs( );
            host.Window.Rebuild( );
            Dispatcher.UIThread.RunJobs( );

            Assert.Equal( "Lagoon", host.Library.Palettes[0].Name );
            Assert.Equal( "Lagoon", host.Find<TextBox>( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ) ).Text );
            Assert.False( host.Styles.Dirty );
        } );
    }
}
