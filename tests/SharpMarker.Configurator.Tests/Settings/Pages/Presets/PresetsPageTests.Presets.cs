using System.Collections.Immutable;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Styles;

namespace SharpMarker.Configurator.Tests;

/// <summary>The named presets, the page reset and the validation of the Presets &amp; colours page.</summary>
public sealed partial class PresetsPageTests
{
    private static StyleLibrary ThreePresets( )
    {
        var style = new Style( new Rgba( 10, 20, 30 ), 4, null, 1, LineCap.Round, LineJoin.Round );
        var text = new TextStyle( "Sans", 20 );
        var marker = new ToolPreset( new Guid( "11111111-1111-1111-1111-111111111111" ), "Marker", Tool.Pen, style, text );
        var arrow = new ToolPreset( new Guid( "22222222-2222-2222-2222-222222222222" ), "Pointer", Tool.Arrow, style, text );

        return PresetsTestHost.Seeded( ) with { Presets = [.. BuiltInStyles.Presets, marker, arrow] };
    }

    private static string[] Names( PresetsTestHost host ) => [.. host.Library.Presets.Select( preset => preset.Name )];

    [AvaloniaFact]
    public async Task NamedPresetsAreListedWithTheirToolAndRenamedInPlace( )
    {
        await PresetsTestHost.Run( host =>
        {
            Assert.Equal( ["Highlighter", "Marker", "Pointer"], Names( host ) );
            Assert.Equal( "Highlighter", host.Find<TextBox>( PresetsNames.PresetName( 0, PresetRow.NameSuffix ) ).Text );
            Assert.Equal( "Marker", host.Find<TextBox>( PresetsNames.PresetName( 1, PresetRow.NameSuffix ) ).Text );

            host.Type( PresetsNames.PresetName( 1, PresetRow.NameSuffix ), "Fine marker" );

            Assert.Equal( ["Highlighter", "Fine marker", "Pointer"], Names( host ) );
            Assert.Equal( Tool.Pen, host.Library.Presets[1].Tool );
            Assert.True( host.Styles.Dirty );

            return Task.CompletedTask;
        }, ThreePresets( ) );
    }

    [AvaloniaFact]
    public async Task PresetsMoveUpAndDownKeepingEverythingElse( )
    {
        await PresetsTestHost.Run( host =>
        {
            Assert.False( host.Find<Button>( PresetsNames.PresetName( 0, PresetRow.UpSuffix ) ).IsEnabled );
            Assert.False( host.Find<Button>( PresetsNames.PresetName( 2, PresetRow.DownSuffix ) ).IsEnabled );

            host.Click( PresetsNames.PresetName( 1, PresetRow.UpSuffix ) );

            Assert.Equal( ["Marker", "Highlighter", "Pointer"], Names( host ) );
            Assert.Equal( Tool.Pen, host.Library.Presets[0].Tool );
            Assert.Equal( "Marker", host.Find<TextBox>( PresetsNames.PresetName( 0, PresetRow.NameSuffix ) ).Text );

            host.Click( PresetsNames.PresetName( 0, PresetRow.DownSuffix ) );
            host.Click( PresetsNames.PresetName( 1, PresetRow.DownSuffix ) );

            Assert.Equal( ["Highlighter", "Pointer", "Marker"], Names( host ) );

            return Task.CompletedTask;
        }, ThreePresets( ) );
    }

    [AvaloniaFact]
    public async Task DeletingAPresetAsksFirstAndTheLastPresetCannotBeDeleted( )
    {
        await PresetsTestHost.Run( host =>
        {
            host.Click( PresetsNames.PresetName( 1, PresetRow.DeleteSuffix ) );

            Assert.Equal( "Delete “Marker”?", host.Text( PresetsNames.PresetName( 1, PresetRow.DeleteSuffix ) + ConfirmAction.QuestionSuffix ) );
            Assert.Equal( 3, host.Library.Presets.Length );

            host.Click( PresetsNames.PresetName( 1, PresetRow.DeleteSuffix ) + ConfirmAction.ConfirmSuffix );

            Assert.Equal( ["Highlighter", "Pointer"], Names( host ) );

            host.Click( PresetsNames.PresetName( 0, PresetRow.DeleteSuffix ) );
            host.Click( PresetsNames.PresetName( 0, PresetRow.DeleteSuffix ) + ConfirmAction.ConfirmSuffix );

            Assert.Equal( ["Pointer"], Names( host ) );
            Assert.False( host.Find<Button>( PresetsNames.PresetName( 0, PresetRow.DeleteSuffix ) ).IsEnabled );

            return Task.CompletedTask;
        }, ThreePresets( ) );
    }

    [AvaloniaFact]
    public async Task TheDeleteQuestionNamesAPresetAsItWasJustRenamed( )
    {
        await PresetsTestHost.Run( host =>
        {
            var delete = PresetsNames.PresetName( 1, PresetRow.DeleteSuffix );

            host.Type( PresetsNames.PresetName( 1, PresetRow.NameSuffix ), "Fine marker" );
            host.Click( delete );
            Assert.Equal( "Delete “Fine marker”?", host.Text( delete + ConfirmAction.QuestionSuffix ) );
            Assert.Equal( "Delete preset Fine marker", AutomationProperties.GetName( host.Find<Button>( delete ) ) );

            host.Click( delete + ConfirmAction.CancelSuffix );
            host.Type( PresetsNames.PresetName( 1, PresetRow.NameSuffix ), "" );
            host.Click( delete );
            Assert.Equal( "Delete this preset", host.Text( delete + ConfirmAction.QuestionSuffix ) );

            return Task.CompletedTask;
        }, ThreePresets( ) );
    }

    [AvaloniaFact]
    public async Task EveryPresetsButtonsAreToldApartAndFollowARename( )
    {
        await PresetsTestHost.Run( host =>
        {
            ControlNameTests.AssertOwnNames( host.Window );
            var up = host.Find<Button>( PresetsNames.PresetName( 1, PresetRow.UpSuffix ) );

            host.Type( PresetsNames.PresetName( 1, PresetRow.NameSuffix ), "Fine marker" );

            Assert.Equal( "Move preset up, Fine marker", AutomationProperties.GetName( up ) );

            return Task.CompletedTask;
        }, ThreePresets( ) );
    }

    [AvaloniaFact]
    public async Task ThePageResetRestoresTheBuiltInLibraryWithEmptySlotsAfterAsking( )
    {
        await PresetsTestHost.Run( host =>
        {
            var reset = host.Find<Button>( EditorNames.ResetPage( ConfiguratorSections.Presets ) );
            Assert.True( reset.IsEnabled );

            host.Click( EditorNames.ResetPage( ConfiguratorSections.Presets ) );

            Assert.True( host.Showing( EditorNames.ResetPage( ConfiguratorSections.Presets ) + ResetPrompt.QuestionSuffix ) );
            Assert.Equal( "Reset 3 settings?", host.Text( EditorNames.ResetPage( ConfiguratorSections.Presets ) + ResetPrompt.QuestionSuffix ) );
            Assert.Equal( 3, host.Library.Presets.Length );

            host.Click( EditorNames.ResetPage( ConfiguratorSections.Presets ) + ResetPrompt.ConfirmSuffix );

            Assert.True( StyleLibraryFingerprint.Same( StyleLibrary.BuiltIns, host.Library ) );
            Assert.All( host.Library.Slots, Assert.Null );
            Assert.Single( host.Library.Presets );
            Assert.False( host.Exists( PresetsNames.SlotName( 1, SlotCard.ColorSuffix ) ) );
            Assert.False( host.Find<Button>( EditorNames.ResetPage( ConfiguratorSections.Presets ) ).IsEnabled );

            return Task.CompletedTask;
        }, ThreePresets( ) );
    }

    [AvaloniaFact]
    public async Task ThePageResetHasNothingToDoOnTheBuiltInLibrary( )
    {
        await PresetsTestHost.Run( host =>
        {
            Assert.False( host.Find<Button>( EditorNames.ResetPage( ConfiguratorSections.Presets ) ).IsEnabled );

            return Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task AnEmptyPaletteNameIsShownOnItsCardAndInTheSaveBarAndBlocksSave( )
    {
        await PresetsTestHost.Run( host =>
        {
            host.Type( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ), "" );

            Assert.False( host.Find<Button>( EditorNames.Save ).IsEnabled );
            Assert.Equal( "Fix to save\nPalette 1: Give it a name.", host.Window.Saving.Bar.Detail );
            Assert.Contains( "Give it a name.", Problems( host ) );

            host.Type( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ), "Back again" );

            Assert.True( host.Find<Button>( EditorNames.Save ).IsEnabled );
            Assert.Equal( "", host.Text( EditorNames.SaveDetail ) );
            Assert.DoesNotContain( "Give it a name.", Problems( host ) );

            return Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task ADuplicatePaletteNameAndAnEmptyPaletteBlockSaveEachOnItsOwnCard( )
    {
        await PresetsTestHost.Run( host =>
        {
            host.Click( PresetsNames.AddPalette );
            host.Type( PresetsNames.PaletteName( 2, PaletteCard.NameSuffix ), "Wayscriber" );

            Assert.False( host.Find<Button>( EditorNames.Save ).IsEnabled );
            Assert.Equal( 2, Problems( host ).Count( problem => problem.StartsWith( "Another one is named", StringComparison.Ordinal ) ) );

            host.Type( PresetsNames.PaletteName( 2, PaletteCard.NameSuffix ), "Second" );
            foreach ( var color in Enumerable.Range( 0, 6 ) )
            {
                host.Click( PresetsNames.PaletteTool( 2, PaletteCard.RemoveInfix, 0 ) );
                Assert.Equal( 5 - color, host.Colors( 2 ).Length );
            }

            SettingsWindowTests.EndFrame( );
            Assert.False( host.Find<Button>( EditorNames.Save ).IsEnabled );
            Assert.Equal( "Fix to save\nPalette 3: Add at least one colour.", host.Window.Saving.Bar.Detail );

            host.Click( PresetsNames.PaletteName( 2, PaletteCard.AddSuffix ) );

            Assert.True( host.Find<Button>( EditorNames.Save ).IsEnabled );

            return Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task ADuplicatePresetNameIsShownOnBothRows( )
    {
        await PresetsTestHost.Run( host =>
        {
            host.Type( PresetsNames.PresetName( 2, PresetRow.NameSuffix ), "Marker" );

            Assert.False( host.Find<Button>( EditorNames.Save ).IsEnabled );
            Assert.Equal(
                "Fix to save\nPreset 2: Another one is named “Marker”.\nPreset 3: Another one is named “Marker”.",
                host.Window.Saving.Bar.Detail );

            return Task.CompletedTask;
        }, ThreePresets( ) );
    }

    [Fact]
    public void EveryLibraryTheStoreRefusesHasAProblemAndEveryValidOneHasNone( )
    {
        var library = StyleLibrary.BuiltIns;
        Assert.Empty( PresetsValidation.Diagnose( library ) );

        var broken = library with { Palettes = [] };
        Assert.Equal( ["Keep at least one palette."], PresetsValidation
            .Diagnose( broken )
            .Select( issue => ConfiguratorText.English.Presets.Problem( issue, ConfiguratorText.English.Documents ) ) );

        var long_ = library with { Palettes = [library.Palettes[0] with { Name = new string( 'x', 65 ) }] };
        Assert.Equal( ["Use at most 64 characters."], PresetsValidation
            .Diagnose( long_ )
            .Select( issue => ConfiguratorText.English.Presets.Problem( issue, ConfiguratorText.English.Documents ) ) );

        var control = library with { Presets = [library.Presets[0] with { Name = "bad\tname" }] };
        Assert.Equal( ["Leave out control characters."], PresetsValidation
            .Diagnose( control )
            .Select( issue => ConfiguratorText.English.Presets.Problem( issue, ConfiguratorText.English.Documents ) ) );

        var width = library with { Slots = PresetsTestHost.Seeded( ).Slots.SetItem( 0, null ).SetItem( 1, PresetsTestHost.Slot( Tool.Pen, default, 0, 1 ) ) };
        Assert.NotNull( StyleLibraryStore.Problem( width ) );
        Assert.Single( PresetsValidation.Diagnose( width ) );
        Assert.Equal( PresetIssueTarget.Library, PresetsValidation.Diagnose( width )[0].Target );
    }

    private static ImmutableArray<string> Problems( PresetsTestHost host ) =>
    [
        .. host
            .Window.GetVisualDescendants( )
            .OfType<TextBlock>( )
            .Where( block => block.IsEffectivelyVisible && block.Foreground == CompanionTheme.Brushes.Danger.Foreground && block.Text is { Length: > 0 } )
            .Select( block => block.Text! )
    ];
}
