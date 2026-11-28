using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class FontPopoverTests
{
    internal static FontField Field( Window window, string name ) => AboutWindowTests.Find<FontField>( window, name + FontField.FieldSuffix );

    internal static TextBox Open( FontField field )
    {
        field.Popup.ShowAt( field.Button );
        Dispatcher.UIThread.RunJobs( );

        return (( Control ) field.Popup.Content!).GetLogicalDescendants( ).OfType<TextBox>( ).Single( );
    }

    internal static void ChooseTyped( Window window, string name, string value ) => ChooseTyped( Field( window, name ), value );

    internal static void ChooseTyped( FontField field, string value )
    {
        var box = Open( field );
        box.Text = value;
        box.RaiseEvent( new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter } );
    }

    [AvaloniaTheory]
    [InlineData( "Code", null, "Code Mono" )]
    [InlineData( "Code", "Code Sans", "Code Sans" )]
    [InlineData( "Uninstalled Face", null, "Uninstalled Face" )]
    [InlineData( "", "Code Sans", "Code Sans" )]
    public async Task EnterInSearchAppliesTheHighlightedOrFirstMatchBeforeRawText( string query, string? highlighted, string expected )
    {
        var chosen = new List<string>( );
        var font = new FontField( ConfiguratorText.English.Controls, "font", "Font family", chosen.Add, ConfiguratorText.English.Structure );
        font.Populate( new( [new( "Code Mono" ), new( "Code Sans" )] ) );
        var window = new Window { Content = font, Width = 600, Height = 500 };
        window.Show( );
        try
        {
            var search = Open( font );
            search.Text = query;
            var list = (( Control ) font.Popup.Content!).GetLogicalDescendants( ).OfType<ListBox>( ).Single( );
            list.SelectedItem = highlighted;
            search.RaiseEvent( new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter } );
            Assert.Equal( [expected], chosen );
            Assert.False( font.Popup.IsOpen );
            await Task.CompletedTask;
        }
        finally
        {
            window.Close( );
        }
    }

    [AvaloniaFact]
    public async Task SearchFiltersFromFontMetadataAndKeyboardCommitsOrCancels( )
    {
        var chosen = new List<string>( );
        var font = new FontField( ConfiguratorText.English.Controls, "font", "Font family", chosen.Add, ConfiguratorText.English.Structure );
        font.Populate( new( [new( "Latin Sans" ), new( "Code Mono", true ), new( "Chinese Sans", Chinese: true )] ) );
        font.Show( "Latin Sans" );
        var window = new Window { Content = font, Width = 600, Height = 500 };
        window.Show( );
        window.UpdateLayout( );
        await AboutWindowTests.Settle( );
        try
        {
            var search = Open( font );
            Assert.True( search.IsFocused );
            var content = ( Control ) font.Popup.Content!;
            var filters = content.GetLogicalDescendants( ).OfType<RadioButton>( ).ToArray( );
            var list = content.GetLogicalDescendants( ).OfType<ListBox>( ).Single( );
            filters[1].IsChecked = true;
            Assert.Equal( ["Code Mono", "Monospace"], list.Items.OfType<string>( ) );
            filters[2].IsChecked = true;
            Assert.Equal( ["Chinese Sans"], list.Items.OfType<string>( ) );
            search.Text = "Chinese";
            search.RaiseEvent( new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Down } );
            list.RaiseEvent( new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter } );
            Assert.Equal( ["Chinese Sans"], chosen );
            Assert.False( font.Popup.IsOpen );
            Assert.Equal( "Chinese Sans", (( TextBlock ) font.Button.Content!).FontFamily.Name );

            search = Open( font );
            search.Text = "discard this";
            search.RaiseEvent( new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape } );
            Assert.Equal( ["Chinese Sans"], chosen );
            Assert.True( font.Button.IsFocused );
        }
        finally
        {
            window.Close( );
        }
    }

    [AvaloniaFact]
    public async Task PointerOpeningAndTypingThenKeyboardSelectionReachTheFontField( )
    {
        var chosen = new List<string>( );
        var font = new FontField( ConfiguratorText.English.Controls, "font", "Font family", chosen.Add, ConfiguratorText.English.Structure );
        font.Populate( new( [new( "Code Mono", true ), new( "Latin Sans" )] ) );
        font.Show( "Latin Sans" );
        var window = new Window { Content = font, Width = 600, Height = 500 };
        window.Show( );
        window.UpdateLayout( );
        try
        {
            var point = font.Button.TranslatePoint( new( font.Button.Bounds.Width / 2, font.Button.Bounds.Height / 2 ), window )!.Value;
            window.MouseDown( point, MouseButton.Left );
            window.MouseUp( point, MouseButton.Left );
            await AboutWindowTests.Settle( );
            Assert.True( font.Popup.IsOpen );
            var content = ( Control ) font.Popup.Content!;
            var search = content.GetLogicalDescendants( ).OfType<TextBox>( ).Single( );
            Assert.True( search.IsFocused );
            window.KeyTextInput( "Code" );
            await AboutWindowTests.Settle( );
            Assert.Equal( "Code", search.Text );
            window.KeyPress( Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null );
            window.KeyPress( Key.Space, RawInputModifiers.None, PhysicalKey.Space, null );
            Assert.Equal( ["Code Mono"], chosen );
            Assert.False( font.Popup.IsOpen );
            Assert.True( font.Button.IsFocused );
            window.KeyPress( Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null );
            window.KeyRelease( Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null );
            await AboutWindowTests.Settle( );
            Assert.True( font.Popup.IsOpen );
            window.KeyPress( Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null );
            Assert.Equal( ["Code Mono"], chosen );
        }
        finally
        {
            window.Close( );
        }
    }
}
