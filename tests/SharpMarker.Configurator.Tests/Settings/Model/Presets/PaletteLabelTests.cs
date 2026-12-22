using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using SharpMarker.Domain;
using SharpMarker.Services.Styles;

namespace SharpMarker.Configurator.Tests;

public sealed class PaletteLabelTests
{
    [AvaloniaFact]
    public async Task RestoringAShortLabelListLeavesSettingsCleanAndAllowsReload( )
    {
        var palette = BuiltInStyles.Palettes[0] with { Labels = ["Accent"] };
        await PresetsTestHost.Run( async host =>
        {
            var field = host.Find<ColorField>( PresetsNames.PaletteColor( 0, 0 ) );
            Assert.True( field.Focus( NavigationMethod.Tab ) );
            host.Window.KeyPress( Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null );
            await AboutWindowTests.Settle( );
            var label = PresetsNames.PaletteTool( 0, PaletteCard.LabelInfix, 0 );
            host.Type( label, "Changed" );
            await AboutWindowTests.Settle( );
            Assert.True( host.Styles.Dirty );
            Assert.False( await host.Styles.ReloadAsync( ) );

            host.Type( label, "Accent" );
            await AboutWindowTests.Settle( );
            Assert.False( host.Styles.Dirty );
            Assert.True( await host.Styles.ReloadAsync( ) );
            Assert.Equal( ["Accent"], host.Library.Palettes[0].Labels!.Value );
        }, StyleLibrary.BuiltIns with { Palettes = [palette] } );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task EditingALabelUpdatesTheCaptionAndSavesTheLibrary( bool chinese )
    {
        var text = ConfiguratorTestText.ForScenario( chinese ? null : false );
        await PresetsTestHost.Run( async host =>
        {
            var field = host.Find<ColorField>( PresetsNames.PaletteColor( 0, 0 ) );
            Assert.True( field.Focus( NavigationMethod.Tab ) );
            host.Window.KeyPress( Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null );
            await AboutWindowTests.Settle( );
            Assert.True( field.Popup.IsOpen );
            var box = host.Find<TextBox>( PresetsNames.PaletteTool( 0, PaletteCard.LabelInfix, 0 ) );
            Assert.Equal( chinese ? "红色" : "Red", box.PlaceholderText );
            Assert.Equal( 32, box.MaxLength );
            Assert.Equal( chinese ? "标签" : "Label", AutomationProperties.GetName( box ) );
            host.Type( box.Name!, "  Accent  " );
            await AboutWindowTests.Settle( );
            Assert.Equal( "Accent", host.Text( PresetsNames.PaletteTool( 0, PaletteCard.CaptionInfix, 0 ) ) );
            Assert.Equal( chinese ? "Accent，Wayscriber，#ff4040" : "Accent, Wayscriber, #ff4040", AutomationProperties.GetName( field ) );
            field.Close( );
            host.Click( EditorNames.Save );
            await host.UntilIdleAsync( ( ) => !host.Styles.Dirty );
            Assert.Equal( "Accent", host.Store.Load( ).Value!.Palettes[0].Labels!.Value[0] );
        }, text: text );
    }

    [Fact]
    public void MovingAndRemovingAColourKeepItsLabelAttached( )
    {
        var library = StyleLibrary.BuiltIns;
        library = StyleEdits.SetPaletteLabel( library, 0, 0, "First" );
        library = StyleEdits.SetPaletteLabel( library, 0, 1, "Second" );
        library = StyleEdits.MovePaletteColor( library, 0, 0, 1 );
        Assert.Equal( ["Second", "First"], library.Palettes[0].Labels!.Value );
        library = StyleEdits.RemovePaletteColor( library, 0, 0 );
        Assert.Equal( ["First"], library.Palettes[0].Labels!.Value );
    }

    [AvaloniaFact]
    public async Task QueuedEditorEventsCannotReplaceTheNextPalettesLabelsAfterDeletion( )
    {
        var palette = BuiltInStyles.Palettes[0];
        var library = StyleLibrary.BuiltIns with
        {
            Palettes = [palette with { Labels = ["First"] }, palette with { Name = "Other", Labels = ["Keep me"] }]
        };

        await PresetsTestHost.Run( async host =>
        {
            var delete = PresetsNames.PaletteName( 0, PaletteCard.DeleteSuffix );
            host.Click( delete );
            host.Click( delete + ConfirmAction.ConfirmSuffix );
            await AboutWindowTests.Settle( );

            var remaining = Assert.Single( host.Library.Palettes );
            Assert.Equal( "Other", remaining.Name );
            Assert.Equal( "Keep me", remaining.Labels!.Value[0] );
            Assert.Equal( "Keep me", host.Text( PresetsNames.PaletteTool( 0, PaletteCard.CaptionInfix, 0 ) ) );
        }, library );
    }
}
