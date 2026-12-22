using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;

namespace SharpMarker.Configurator.Tests;

/// <summary>A palette colour's move and remove buttons show only while the pointer is over the chip or focus is inside it.</summary>
public sealed class PaletteChipToolsTests
{
    private static readonly string Left = PresetsNames.PaletteTool( 0, PaletteCard.LeftInfix, 1 );

    private static readonly string Remove = PresetsNames.PaletteTool( 0, PaletteCard.RemoveInfix, 1 );

    private static readonly string Right = PresetsNames.PaletteTool( 0, PaletteCard.RightInfix, 1 );

    [AvaloniaFact]
    public async Task TheButtonsAreHiddenAtRestButKeepTheirNamesAndTabStops( )
    {
        await PresetsTestHost.Run( host =>
        {
            Assert.Equal( 0, Tools( host, Left ).Opacity );
            foreach ( var (name, label) in new[] { (Left, "Move colour 2 left"), (Remove, "Remove colour 2"), (Right, "Move colour 2 right") } )
            {
                var button = host.Find<Button>( name );

                Assert.Equal( label + ", Wayscriber", AutomationProperties.GetName( button ) );
                Assert.True( button.IsTabStop );
                Assert.True( button.Focusable );
                Assert.True( button.IsEffectivelyVisible );
            }

            return Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task ThePointerOverTheChipShowsTheButtonsAndLeavingHidesThem( )
    {
        await PresetsTestHost.Run( host =>
        {
            var chip = Chip( host, Left );
            var inside = host.Find<ColorField>( PresetsNames.PaletteColor( 0, 1 ) ).TranslatePoint( new Point( 4, 4 ), host.Window )!.Value;
            var outside = host.Find<TextBox>( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ) ).TranslatePoint( new Point( 4, 4 ), host.Window )!.Value;

            host.Window.MouseMove( inside );

            Assert.Equal( 1, Tools( host, Left ).Opacity );
            Assert.Equal( 0, Tools( host, PresetsNames.PaletteTool( 0, PaletteCard.LeftInfix, 2 ) ).Opacity );
            Assert.True( chip.IsPointerOver );

            host.Window.MouseMove( outside );

            Assert.Equal( 0, Tools( host, Left ).Opacity );

            return Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task KeyboardFocusInsideTheChipShowsTheButtonsUntilItLeaves( )
    {
        await PresetsTestHost.Run( host =>
        {
            host.Find<Button>( Remove ).Focus( NavigationMethod.Tab );

            Assert.Equal( 1, Tools( host, Left ).Opacity );

            host.Find<TextBox>( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ) ).Focus( NavigationMethod.Tab );

            Assert.Equal( 0, Tools( host, Left ).Opacity );

            return Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task ShowingTheButtonsDoesNotMoveTheChips( )
    {
        await PresetsTestHost.Run( host =>
        {
            var chips = new[] { PresetsNames.PaletteColor( 0, 0 ), PresetsNames.PaletteColor( 0, 1 ), PresetsNames.PaletteColor( 0, 5 ),
                PresetsNames.PaletteName( 0, PaletteCard.AddSuffix ) };
            var before = chips.Select( name => host.Find<Control>( name ).Bounds ).ToArray( );
            var card = host.Find<Button>( PresetsNames.PaletteName( 0, PaletteCard.AddSuffix ) ).GetVisualAncestors( ).OfType<Border>( ).Last( ).Bounds;

            host.Find<Button>( Remove ).Focus( NavigationMethod.Tab );
            host.Window.UpdateLayout( );

            Assert.Equal( before, chips.Select( name => host.Find<Control>( name ).Bounds ).ToArray( ) );
            Assert.Equal( card, host.Find<Button>( PresetsNames.PaletteName( 0,
                PaletteCard.AddSuffix ) ).GetVisualAncestors( ).OfType<Border>( ).Last( ).Bounds );

            return Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task TheEndsStayDisabledWhileTheButtonsShow( )
    {
        await PresetsTestHost.Run( host =>
        {
            host.Find<Button>( PresetsNames.PaletteTool( 0, PaletteCard.RemoveInfix, 0 ) ).Focus( NavigationMethod.Tab );
            host.Find<Button>( PresetsNames.PaletteTool( 0, PaletteCard.RemoveInfix, 5 ) ).Focus( NavigationMethod.Tab );

            Assert.Equal( 1, Tools( host, PresetsNames.PaletteTool( 0, PaletteCard.LeftInfix, 5 ) ).Opacity );
            Assert.False( host.Find<Button>( PresetsNames.PaletteTool( 0, PaletteCard.LeftInfix, 0 ) ).IsEnabled );
            Assert.False( host.Find<Button>( PresetsNames.PaletteTool( 0, PaletteCard.RightInfix, 5 ) ).IsEnabled );
            Assert.True( host.Find<Button>( PresetsNames.PaletteTool( 0, PaletteCard.LeftInfix, 5 ) ).IsEnabled );
            Assert.True( host.Find<Button>( PresetsNames.PaletteTool( 0, PaletteCard.RightInfix, 0 ) ).IsEnabled );

            return Task.CompletedTask;
        } );
    }

    private static StackPanel Tools( PresetsTestHost host, string name ) => ( StackPanel ) host.Find<Button>( name ).Parent!;

    private static StackPanel Chip( PresetsTestHost host, string name ) => ( StackPanel ) Tools( host, name ).Parent!;
}
