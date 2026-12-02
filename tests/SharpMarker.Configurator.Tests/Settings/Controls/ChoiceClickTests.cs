using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace SharpMarker.Configurator.Tests;

/// <summary>Opens every choice list with a real click, which moves focus into the list and refreshes the window's controls.</summary>
public sealed class ChoiceClickTests
{
    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( null )]
    [Trait( "Category", "MacKnownFailure" )]
    public async Task ClickingEveryChoiceOpensItsList( bool? pseudo )
    {
        var failures = new List<string>( );
        await PresetsTestHost.Run( async host =>
        {
            var window = host.Window;
            var sections = EditorTests.Sections( window ).Items.OfType<ListBoxItem>( ).Select( item => item.Tag ).OfType<string>( ).ToArray( );
            foreach ( var section in sections )
            {
                EditorTests.SelectSection( window, section );
                await AboutWindowTests.Settle( );

                // Editable choices (font family and cycle) take a click as text editing; their lists open from the arrow or the keyboard.
                var combos = window.GetVisualDescendants( ).OfType<ComboBox>( ).Where( CanOpenChoice );
                foreach ( var combo in combos.ToArray( ) )
                {
                    Click( window, combo );
                    if ( !combo.IsDropDownOpen )
                    {
                        failures.Add( $"{section}/{combo.Name}" );
                    }

                    combo.IsDropDownOpen = false;
                    Dispatcher.UIThread.RunJobs( );
                }
            }
        }, PresetsTestHost.Seeded( ), section: "ui", text: ConfiguratorTestText.ForScenario( pseudo ) );

        Assert.Empty( failures );
    }

    [AvaloniaFact]
    public async Task ClickingTheLanguageChoiceKeepsItsItemsAndChoosesALanguage( )
    {
        await PresetsTestHost.Run( async host =>
        {
            var combo = host.Find<ComboBox>( "ui_language" );
            var items = combo.ItemsSource;
            Click( host.Window, combo );
            Assert.True( combo.IsDropDownOpen );
            Assert.Same( items, combo.ItemsSource );
            host.Window.KeyPress( Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null );
            host.Window.KeyPress( Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null );
            Dispatcher.UIThread.RunJobs( );
            Assert.False( combo.IsDropDownOpen );
            Assert.Equal( "en", host.Document.Config.Ui.Language );
            Assert.Same( items, combo.ItemsSource );
            await Task.CompletedTask;
        }, PresetsTestHost.Seeded( ), section: "ui" );
    }

    private static void Click( Window window, Control control )
    {
        control.BringIntoView( );
        Dispatcher.UIThread.RunJobs( );
        window.UpdateLayout( );
        var center = control.TranslatePoint( new Point( control.Bounds.Width / 2, control.Bounds.Height / 2 ), window )!.Value;
        window.MouseDown( center, MouseButton.Left );
        window.MouseUp( center, MouseButton.Left );
        Dispatcher.UIThread.RunJobs( );
    }

    private static bool CanOpenChoice( ComboBox combo ) => combo.IsEffectivelyVisible && combo.IsEffectivelyEnabled && !combo.IsEditable;
}
