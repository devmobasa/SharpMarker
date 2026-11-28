using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class SegmentedChoiceTests
{
    [AvaloniaFact]
    public void ChoicesWithoutTheirOwnIconRenderOnlyTheirCaption( )
    {
        var combo = new ComboBox { ItemsSource = new[] { "Viewport", "FitViewportToPage", "FitContentToPage" }, SelectedItem = "Viewport" };
        var choice = new SegmentedChoice( combo, "choice", "fit", ConfiguratorText.English.Choices );
        var strip = Assert.IsType<StackPanel>( choice.Children.OfType<Border>( ).Single( ).Child );
        var buttons = strip.Children.OfType<ToggleButton>( ).ToArray( );
        Assert.Equal( 3, buttons.Length );
        foreach ( var button in buttons )
        {
            Assert.IsType<TextBlock>( button.Content );
        }
    }

    [AvaloniaFact]
    public async Task DefaultBackgroundOffersAllThreeModesInTheWideWindow( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            window.Width = 1100;
            EditorTests.SelectSection( window, ConfiguratorSections.Overlay );
            var combo = AboutWindowTests.Find<ComboBox>( window, "overlay_defaultMode" );
            var choice = combo.GetVisualAncestors( ).OfType<SegmentedChoice>( ).Single( );
            Assert.True( choice.UsesSegments );
            var blackboard = choice.GetVisualDescendants( ).OfType<ToggleButton>( ).Single( button => Equals( button.Tag, "Blackboard" ) );
            Assert.True( blackboard.Focus( NavigationMethod.Tab ) );
            window.KeyPress( Key.Space, RawInputModifiers.None, PhysicalKey.Space, null );
            window.KeyRelease( Key.Space, RawInputModifiers.None, PhysicalKey.Space, null );
            Assert.Equal( SharpMarker.Config.OverlayMode.Blackboard, document.Config.Overlay.DefaultMode );
            window.KeyPress( Key.Left, RawInputModifiers.None, PhysicalKey.ArrowLeft, null );
            Assert.Equal( SharpMarker.Config.OverlayMode.Whiteboard, document.Config.Overlay.DefaultMode );
            var transparent = choice.GetVisualDescendants( ).OfType<ToggleButton>( ).Single( button => Equals( button.Tag, "Transparent" ) );
            var point = transparent.TranslatePoint( new( transparent.Bounds.Width / 2, transparent.Bounds.Height / 2 ), window )!.Value;
            window.MouseDown( point, MouseButton.Left );
            window.MouseUp( point, MouseButton.Left );
            Assert.Equal( SharpMarker.Config.OverlayMode.Transparent, document.Config.Overlay.DefaultMode );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task WideShortChoicesUseSegmentsAndKeyboardSelectionWhileNarrowOrLongLabelsUseTheDropdown( )
    {
        var combo = new ComboBox { ItemsSource = new[] { "Auto", "Portrait", "Landscape" }, SelectedItem = "Auto" };
        var choice = new SegmentedChoice( combo, "choice", "orientation", ConfiguratorText.English.Choices );
        var window = new Window { Width = 1100, Height = 500, Content = choice };
        window.Show( );
        window.UpdateLayout( );
        try
        {
            Assert.True( choice.UsesSegments );
            Assert.False( combo.IsVisible );
            var buttons = choice.GetVisualDescendants( ).OfType<ToggleButton>( ).Where( button => button.Tag is string ).ToArray( );
            buttons[0].RaiseEvent( new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Right } );
            Assert.Equal( "Portrait", combo.SelectedItem );
            Assert.True( buttons[1].IsChecked );
            window.Width = 640;
            window.UpdateLayout( );
            await AboutWindowTests.Settle( );
            Assert.False( choice.UsesSegments );
            Assert.True( combo.IsVisible );
            Assert.Equal( "Portrait", combo.SelectedItem );

            var longCombo = new ComboBox { ItemsSource = new[] { "Auto", "Portrait", "Landscape" }, SelectedItem = "Portrait" };
            var longText = new EnglishChoiceText( caption => caption + " extra words to exercise a long translated caption" );
            var longChoice = new SegmentedChoice( longCombo, "long-choice", "orientation", longText );
            window.Content = longChoice;
            window.Width = 1100;
            window.UpdateLayout( );
            await AboutWindowTests.Settle( );
            Assert.False( longChoice.UsesSegments );
            Assert.True( longCombo.IsVisible );
            Assert.Equal( "Portrait", longCombo.SelectedItem );
        }
        finally
        {
            window.Close( );
        }
    }
}
