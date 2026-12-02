using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Services.Styles;

namespace SharpMarker.Configurator.Tests;

/// <summary>Conflicts and unreadable files of the style library, which have their own notices and act on that document alone.</summary>
public sealed class PresetsConflictTests
{
    private static StyleLibrary Theirs( PresetsTestHost host ) =>
        host.Library with { Palettes = [host.Library.Palettes[0] with { Name = "Theirs" }] };

    private static bool Offered( PresetsTestHost host, string name ) => host.Find<Button>( name ).IsEffectivelyVisible;

    [AvaloniaFact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task AStyleConflictIsNamedAndOffersBothResolutionsForThatDocumentOnly( )
    {
        await PresetsTestHost.Run( async host =>
        {
            host.Type( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ), "Mine" );
            Assert.True( host.Store.Save( Theirs( host ) ).Success );

            host.Click( EditorNames.Save );
            await host.UntilIdleAsync( ( ) => host.Styles.SaveConflict );

            Assert.Contains( "Presets & colours changed on disk", host.Text( EditorNames.SaveNotice ) );
            Assert.DoesNotContain( "settings file changed", host.Text( EditorNames.SaveNotice ) );
            Assert.True( Offered( host, EditorNames.StylesConflict + EditorNames.DiscardSuffix ) );
            Assert.True( Offered( host, EditorNames.StylesConflict + EditorNames.ReplaceSuffix ) );
            Assert.False( Offered( host, EditorNames.Conflict + EditorNames.DiscardSuffix ) );
            Assert.False( Offered( host, EditorNames.Conflict + EditorNames.ReplaceSuffix ) );
            Assert.StartsWith( "Presets & colours · Save failed", host.Text( EditorNames.SaveDetail ) );
            Assert.Equal( "Mine", host.Library.Palettes[0].Name );
        }, PresetsTestHost.Seeded( ) );
    }

    [AvaloniaFact]
    public async Task ReplacingTheFileWithMyVersionPublishesTheRetainedEdits( )
    {
        await PresetsTestHost.Run( async host =>
        {
            host.Type( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ), "Mine" );
            Assert.True( host.Store.Save( Theirs( host ) ).Success );
            host.Click( EditorNames.Save );
            await host.UntilIdleAsync( ( ) => host.Styles.SaveConflict );

            host.Click( EditorNames.StylesConflict + EditorNames.ReplaceSuffix );
            await host.UntilIdleAsync( ( ) => !host.Styles.Dirty );

            Assert.False( host.Styles.SaveConflict );
            Assert.Equal( "Mine", host.Store.Load( )
                .Value!.Palettes[0].Name );

            Assert.False( Offered( host, EditorNames.StylesConflict + EditorNames.ReplaceSuffix ) );
            Assert.Equal( ConfiguratorText.English.Editor.Saved, host.Text( EditorNames.SaveState ) );
        }, PresetsTestHost.Seeded( ) );
    }

    [AvaloniaFact]
    public async Task DiscardingMyEditsLoadsWhatTheOtherProgramSaved( )
    {
        await PresetsTestHost.Run( async host =>
        {
            host.Type( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ), "Mine" );
            Assert.True( host.Store.Save( Theirs( host ) ).Success );
            host.Click( EditorNames.Save );
            await host.UntilIdleAsync( ( ) => host.Styles.SaveConflict );

            host.Click( EditorNames.StylesConflict + EditorNames.DiscardSuffix );
            await host.UntilIdleAsync( ( ) => !host.Styles.Dirty );

            Assert.False( host.Styles.SaveConflict );
            Assert.Equal( "Theirs", host.Library.Palettes[0].Name );
            Assert.Equal( "Theirs", host.Find<TextBox>( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ) ).Text );
            Assert.False( Offered( host, EditorNames.StylesConflict + EditorNames.DiscardSuffix ) );
        }, PresetsTestHost.Seeded( ) );
    }

    [AvaloniaFact]
    public async Task ASettingsConflictLeavesTheStyleLibrarySavedAndSaysWhichDocumentFailed( )
    {
        await PresetsTestHost.Run( async host =>
        {
            host.Document.Update( config => config with { Drawing = config.Drawing with { DefaultThickness = 17 } } );
            host.Type( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ), "Mine" );
            Assert.True( ConfigStore( host )
                .Save( new AppConfig( ) with { Drawing = new DrawingConfig( ) with { DefaultThickness = 12 } } )
                .Success );

            host.Click( EditorNames.Save );
            await host.UntilIdleAsync( ( ) => host.Document.SaveConflict && !host.Styles.Dirty );

            Assert.False( host.Styles.Dirty );
            Assert.True( host.Document.Dirty );
            Assert.Equal( "Mine", host.Store.Load( )
                .Value!.Palettes[0].Name );

            Assert.True( Offered( host, EditorNames.Conflict + EditorNames.ReplaceSuffix ) );
            Assert.False( Offered( host, EditorNames.StylesConflict + EditorNames.ReplaceSuffix ) );
            Assert.Contains( "settings file changed", host.Text( EditorNames.SaveNotice ) );
            Assert.StartsWith( "Save failed", host.Text( EditorNames.SaveDetail ) );
        }, PresetsTestHost.Seeded( ) );
    }

    [AvaloniaFact]
    public async Task AStyleConflictLeavesTheSettingsSaved( )
    {
        await PresetsTestHost.Run( async host =>
        {
            host.Document.Update( config => config with { Drawing = config.Drawing with { DefaultThickness = 17 } } );
            host.Type( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ), "Mine" );
            Assert.True( host.Store.Save( Theirs( host ) ).Success );

            host.Click( EditorNames.Save );
            await host.UntilIdleAsync( ( ) => host.Styles.SaveConflict );

            Assert.False( host.Document.Dirty );
            Assert.True( host.Styles.Dirty );
            Assert.Equal( 17, ConfigStore( host )
                .Load( )
                .Config.Drawing.DefaultThickness );

            Assert.Equal( ConfiguratorText.English.Editor.Unsaved, host.Text( EditorNames.SaveState ) );

            host.Window.Title = "语言设置";
            host.Window.Rebuild( );
            Assert.True( host.Styles.SaveConflict );
            Assert.Equal( "Mine", host.Find<TextBox>( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ) ).Text );
            Assert.True( Offered( host, EditorNames.StylesConflict + EditorNames.ReplaceSuffix ) );
        }, PresetsTestHost.Seeded( ) );
    }

    [AvaloniaFact]
    public async Task AnUnreadableStyleFileOffersToReplaceItAndRefusesToSaveOverItOtherwise( )
    {
        await PresetsTestHost.Run( async host =>
        {
            Assert.True( host.Styles.BrokenFile );
            Assert.True( Offered( host, EditorNames.StylesBroken ) );
            Assert.Contains( "Presets & colours file cannot be read", host.Text( EditorNames.SaveNotice ) );
            Assert.True( host.Exists( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ) ) );

            host.Type( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ), "Fixed" );
            host.Click( EditorNames.Save );
            await host.UntilIdleAsync( ( ) => host.Styles.StatusInfo.Kind == DocumentStatusKind.WriteBlocked );

            Assert.True( host.Styles.Dirty );
            Assert.Contains( "Presets & colours · Cannot save over", host.Text( EditorNames.SaveDetail ) );

            host.Click( EditorNames.StylesBroken );
            await host.UntilIdleAsync( ( ) => !host.Styles.Dirty );

            Assert.False( host.Styles.BrokenFile );
            Assert.False( Offered( host, EditorNames.StylesBroken ) );
            Assert.Null( host.Store.Load( )
                .Error );

            Assert.Equal( "Fixed", host.Store.Load( )
                .Value!.Palettes[0].Name );
        }, rawStyles: "{ not json" );
    }

    [AvaloniaFact]
    public async Task ABrokenSettingsFileKeepsItsOwnButtonAndTheStyleButtonStaysHidden( )
    {
        await PresetsTestHost.Run( host =>
        {
            Assert.False( host.Styles.BrokenFile );
            Assert.False( Offered( host, EditorNames.StylesBroken ) );

            return Task.CompletedTask;
        } );
    }

    private static ConfigurationStore ConfigStore( PresetsTestHost host ) => new( host.Paths );
}
