using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Headless.XUnit;
using SharpMarker.Domain;

namespace SharpMarker.Configurator.Tests;

/// <summary>
/// Balanced palette… adds evenly spaced hues at one perceived lightness to the draft, which Discard takes back, and a palette chip hard
/// to see on the default whiteboard or blackboard shows a warning dot whose tooltip names the board.
/// </summary>
public sealed class BalancedPaletteTests
{
    private const string Form = PresetsNames.BalancedPalette;

    [AvaloniaFact]
    public async Task TheFormPreviewsTheChosenCountAndAddsItAsANewPalette( )
    {
        await PresetsTestHost.Run( host =>
        {
            var before = host.Library.Palettes.Length;
            host.Click( Form );
            Assert.True( host.Showing( Form + BalancedPaletteForm.PreviewSuffix ) );

            host.Find<NumericUpDown>( Form + BalancedPaletteForm.CountSuffix ).Value = 10;
            host.Find<ComboBox>( Form + BalancedPaletteForm.ToneSuffix ).SelectedIndex = 1;

            Assert.Equal( 10, host.Find<WrapPanel>( Form + BalancedPaletteForm.PreviewSuffix ).Children.Count );
            host.Click( Form + BalancedPaletteForm.AddSuffix );

            var added = host.Library.Palettes[^1];
            Assert.Equal( before + 1, host.Library.Palettes.Length );
            Assert.Equal( "Balanced · Dark boards", added.Name );
            Assert.Equal( BalancedPalette.Create( 10, BoardTone.Dark ), added.Colors );
            Assert.False( host.Showing( Form + BalancedPaletteForm.PreviewSuffix ) );
            Assert.True( host.Find<TextBox>( PresetsNames.PaletteName( before, PaletteCard.NameSuffix ) ).IsFocused );

            return Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task DiscardTakesTheBalancedPaletteBackAndASecondOneIsNumbered( )
    {
        await PresetsTestHost.Run( async host =>
        {
            var before = host.Library.Palettes;
            host.Click( Form );
            host.Click( Form + BalancedPaletteForm.AddSuffix );
            host.Click( Form );
            host.Click( Form + BalancedPaletteForm.AddSuffix );

            Assert.Equal( ["Balanced · Light boards", "Balanced · Light boards 2"], host.Library.Palettes[^2..].Select( palette => palette.Name ) );

            await host.Styles.ReloadAsync( discard: true );

            Assert.Equal( before, host.Library.Palettes );
        } );
    }

    [AvaloniaFact]
    public async Task CancelClosesTheFormAndChangesNothing( )
    {
        await PresetsTestHost.Run( host =>
        {
            var before = host.Library;
            host.Click( Form );
            host.Click( Form + BalancedPaletteForm.CancelSuffix );

            Assert.False( host.Showing( Form + BalancedPaletteForm.PreviewSuffix ) );
            Assert.Same( before, host.Library );

            return Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task AYellowChipWarnsAboutTheWhiteboardAndARedOneDoesNot( )
    {
        await PresetsTestHost.Run( host =>
        {
            var red = PresetsNames.PaletteColor( 0, 0 );
            var yellow = PresetsNames.PaletteColor( 0, 3 );

            Assert.False( Dot( host, red ).IsVisible );
            Assert.True( Dot( host, yellow ).IsVisible );
            Assert.Equal( "Yellow · shortcut Y · Hard to see on the whiteboard", ToolTip.GetTip( host.Find<ColorField>( yellow ) ) );
            Assert.Equal( "Hard to see on the whiteboard", AutomationProperties.GetHelpText( host.Find<ColorField>( yellow ) ) );
            Assert.Equal( "Red · shortcut R", ToolTip.GetTip( host.Find<ColorField>( red ) ) );

            return Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task EditingAChipToNavyWarnsAboutTheBlackboardAtOnce( )
    {
        await PresetsTestHost.Run( host =>
        {
            var red = PresetsNames.PaletteColor( 0, 0 );
            host.TypeColor( red, "#000080" );

            Assert.True( Dot( host, red ).IsVisible );
            Assert.Equal( "Red · shortcut R · Hard to see on the blackboard", ToolTip.GetTip( host.Find<ColorField>( red ) ) );

            return Task.CompletedTask;
        } );
    }

    private static Ellipse Dot( PresetsTestHost host, string chip ) => host.Find<Ellipse>( chip + PaletteChipWarning.DotSuffix );
}
