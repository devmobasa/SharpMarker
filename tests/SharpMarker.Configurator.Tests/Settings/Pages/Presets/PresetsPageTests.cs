using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Styles;

namespace SharpMarker.Configurator.Tests;

/// <summary>The quick-colour palettes of the Presets &amp; colours page: colours, names, order, adding, deleting and restoring.</summary>
public sealed partial class PresetsPageTests
{
    private static readonly Rgba Red = new( 255, 64, 64 );

    private static readonly Rgba Green = new( 67, 217, 81 );

    [AvaloniaFact]
    public async Task APaletteColourIsEditedInItsFlyoutAndOnlyACompleteColourIsTaken( )
    {
        await PresetsTestHost.Run( host =>
        {
            Assert.False( host.Styles.Dirty );

            host.TypeColor( PresetsNames.PaletteColor( 0, 1 ), "#11223" );
            Assert.False( host.Styles.Dirty );

            host.TypeColor( PresetsNames.PaletteColor( 0, 1 ), "#112233" );

            Assert.Equal( new Rgba( 0x11, 0x22, 0x33 ), host.Colors( 0 )[1] );
            Assert.Equal( Red, host.Colors( 0 )[0] );
            Assert.True( host.Styles.Dirty );
            Assert.Equal( "#112233", host.Find<ColorField>( PresetsNames.PaletteColor( 0, 1 ) ).Text );

            host.TypeColor( PresetsNames.PaletteColor( 0, 1 ), "#43d951cc" );
            Assert.Equal( new Rgba( 0x43, 0xd9, 0x51, 0xcc ), host.Colors( 0 )[1] );

            return Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task ANamedColourFromTheFlyoutReplacesTheChipColour( )
    {
        await PresetsTestHost.Run( host =>
        {
            var chip = host.Find<ColorField>( PresetsNames.PaletteColor( 0, 0 ) );
            AboutWindowTests.Click( chip.Swatches.Single( swatch =>
                swatch.Name == PresetsNames.PaletteColor( 0, 0 ) + ColorField.SwatchInfix + TokenNames.Blue ) );

            Assert.Equal( new Rgba( 64, 156, 255 ), host.Colors( 0 )[0] );
            Assert.Equal( "#409cff", chip.Text );

            return Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task AddingAColourAppendsTheNextNamedOneAndRemovingTakesAChipOut( )
    {
        await PresetsTestHost.Run( host =>
        {
            Assert.Equal( 6, host.Colors( 0 ).Length );

            host.Click( PresetsNames.PaletteName( 0, PaletteCard.AddSuffix ) );

            Assert.Equal( 7, host.Colors( 0 ).Length );
            Assert.Equal( new Rgba( 175, 82, 222 ), host.Colors( 0 )[6] );
            Assert.True( host.Exists( PresetsNames.PaletteColor( 0, 6 ) ) );

            host.Click( PresetsNames.PaletteTool( 0, PaletteCard.RemoveInfix, 0 ) );

            Assert.Equal( 6, host.Colors( 0 ).Length );
            Assert.Equal( Green, host.Colors( 0 )[0] );
            Assert.False( host.Exists( PresetsNames.PaletteColor( 0, 6 ) ) );

            return Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task ColoursMoveLeftAndRightAndTheEndsCannotMoveOutward( )
    {
        await PresetsTestHost.Run( host =>
        {
            Assert.False( host.Find<Avalonia.Controls.Button>( PresetsNames.PaletteTool( 0, PaletteCard.LeftInfix, 0 ) ).IsEnabled );
            Assert.False( host.Find<Avalonia.Controls.Button>( PresetsNames.PaletteTool( 0, PaletteCard.RightInfix, 5 ) ).IsEnabled );

            host.Click( PresetsNames.PaletteTool( 0, PaletteCard.RightInfix, 0 ) );

            Assert.Equal( [Green, Red], host.Colors( 0 )[..2] );

            host.Click( PresetsNames.PaletteTool( 0, PaletteCard.LeftInfix, 1 ) );

            Assert.Equal( [Red, Green], host.Colors( 0 )[..2] );
            Assert.False( host.Styles.Dirty );

            return Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task APaletteIsRenamedInPlace( )
    {
        await PresetsTestHost.Run( host =>
        {
            host.Type( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ), "Team colours" );

            Assert.Equal( "Team colours", host.Library.Palettes[0].Name );
            Assert.True( host.Styles.Dirty );

            return Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task DeletingAPaletteAsksFirstAndTheLastPaletteCannotBeDeleted( )
    {
        await PresetsTestHost.Run( host =>
        {
            Assert.False( host.Find<Avalonia.Controls.Button>( PresetsNames.PaletteName( 0, PaletteCard.DeleteSuffix ) ).IsEnabled );

            host.Click( PresetsNames.AddPalette );

            Assert.Equal( ["Wayscriber", "Palette 1"], host.Library.Palettes.Select( palette => palette.Name ) );
            Assert.True( host.Find<Avalonia.Controls.Button>( PresetsNames.PaletteName( 1, PaletteCard.DeleteSuffix ) ).IsEnabled );

            host.Click( PresetsNames.PaletteName( 1, PaletteCard.DeleteSuffix ) );

            Assert.True( host.Showing( PresetsNames.PaletteName( 1, PaletteCard.DeleteSuffix ) + ConfirmAction.QuestionSuffix ) );
            Assert.Equal( "Delete “Palette 1”?", host.Text( PresetsNames.PaletteName( 1, PaletteCard.DeleteSuffix ) + ConfirmAction.QuestionSuffix ) );
            Assert.Equal( 2, host.Library.Palettes.Length );

            host.Click( PresetsNames.PaletteName( 1, PaletteCard.DeleteSuffix ) + ConfirmAction.CancelSuffix );

            Assert.False( host.Showing( PresetsNames.PaletteName( 1, PaletteCard.DeleteSuffix ) + ConfirmAction.QuestionSuffix ) );
            Assert.Equal( 2, host.Library.Palettes.Length );

            host.Click( PresetsNames.PaletteName( 1, PaletteCard.DeleteSuffix ) );
            host.Click( PresetsNames.PaletteName( 1, PaletteCard.DeleteSuffix ) + ConfirmAction.ConfirmSuffix );

            Assert.Equal( ["Wayscriber"], host.Library.Palettes.Select( palette => palette.Name ) );
            Assert.False( host.Styles.Dirty );

            return Task.CompletedTask;
        }, StyleLibrary.BuiltIns with { Palettes = [BuiltInStyles.Palettes[0]] } );
    }

    [AvaloniaFact]
    public async Task ANewPaletteTakesTheFirstFreeNumberAndTheBuiltInColours( )
    {
        await PresetsTestHost.Run( host =>
        {
            host.Click( PresetsNames.AddPalette );
            host.Click( PresetsNames.AddPalette );
            host.Click( PresetsNames.PaletteName( 1, PaletteCard.DeleteSuffix ) );
            host.Click( PresetsNames.PaletteName( 1, PaletteCard.DeleteSuffix ) + ConfirmAction.ConfirmSuffix );
            host.Click( PresetsNames.AddPalette );

            Assert.Equal( ["Wayscriber", "Palette 2", "Palette 1"], host.Library.Palettes.Select( palette => palette.Name ) );
            Assert.Equal( host.Colors( 0 ), host.Colors( 2 ) );

            return Task.CompletedTask;
        }, StyleLibrary.BuiltIns with { Palettes = [BuiltInStyles.Palettes[0]] } );
    }

    [AvaloniaFact]
    public async Task RestoringTheBuiltInPalettesAsksFirstAndReplacesEveryPalette( )
    {
        await PresetsTestHost.Run( host =>
        {
            Assert.False( host.Find<Avalonia.Controls.Button>( PresetsNames.RestorePalettes ).IsEnabled );

            host.Click( PresetsNames.AddPalette );
            host.Type( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ), "Mine" );
            host.Click( PresetsNames.PaletteTool( 0, PaletteCard.RemoveInfix, 0 ) );

            Assert.True( host.Find<Avalonia.Controls.Button>( PresetsNames.RestorePalettes ).IsEnabled );

            host.Click( PresetsNames.RestorePalettes );

            Assert.True( host.Showing( PresetsNames.RestorePalettes + ConfirmAction.QuestionSuffix ) );
            Assert.Equal( 3, host.Library.Palettes.Length );

            host.Click( PresetsNames.RestorePalettes + ConfirmAction.ConfirmSuffix );

            Assert.True( StyleLibraryFingerprint.Same( StyleLibrary.BuiltIns, host.Library ) );
            Assert.False( host.Styles.Dirty );
            Assert.False( host.Find<Avalonia.Controls.Button>( PresetsNames.RestorePalettes ).IsEnabled );

            return Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task AQuestionStaysOpenWhileTheWindowSettlesAndTheBoxesReportTheirOwnText( )
    {
        await PresetsTestHost.Run( async host =>
        {
            host.Click( PresetsNames.AddPalette );
            host.Click( PresetsNames.PaletteName( 1, PaletteCard.DeleteSuffix ) );
            host.Click( PresetsNames.SlotName( 1, SlotCard.ClearSuffix ) );

            await AboutWindowTests.Settle( );

            Assert.True( host.Showing( PresetsNames.PaletteName( 1, PaletteCard.DeleteSuffix ) + ConfirmAction.QuestionSuffix ) );
            Assert.True( host.Showing( PresetsNames.SlotName( 1, SlotCard.ClearSuffix ) + ConfirmAction.QuestionSuffix ) );
        }, PresetsTestHost.Seeded( ) );
    }

    [AvaloniaFact]
    public async Task AnEditTakesBackAnOpenQuestion( )
    {
        await PresetsTestHost.Run( host =>
        {
            host.Click( PresetsNames.AddPalette );
            host.Click( PresetsNames.PaletteName( 1, PaletteCard.DeleteSuffix ) );
            Assert.True( host.Showing( PresetsNames.PaletteName( 1, PaletteCard.DeleteSuffix ) + ConfirmAction.QuestionSuffix ) );

            host.Type( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ), "Other" );

            Assert.False( host.Showing( PresetsNames.PaletteName( 1, PaletteCard.DeleteSuffix ) + ConfirmAction.QuestionSuffix ) );
            Assert.Equal( 3, host.Library.Palettes.Length );

            return Task.CompletedTask;
        } );
    }
}
