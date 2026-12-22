using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>The colour field: its flyout, hex validation, None, the keyboard path, and how the Boards page uses it.</summary>
public sealed class ColorFieldTests
{
    private const string FieldName = "color";

    [Theory]
    [InlineData( "#203040", 255, 32, 48, 64 )]
    [InlineData( "#20304080", 128, 32, 48, 64 )]
    [InlineData( " #FFD166 ", 255, 255, 209, 102 )]
    [InlineData( "#2a4", 255, 34, 170, 68 )]
    public void HexColoursParseShortOrWithOrWithoutAlpha( string text, int alpha, int red, int green, int blue )
    {
        Assert.Equal( Color.FromArgb( ( byte ) alpha, ( byte ) red, ( byte ) green, ( byte ) blue ), ColorText.Parse( text ) );
    }

    [Theory]
    [InlineData( "" )]
    [InlineData( "#12" )]
    [InlineData( "203040" )]
    [InlineData( "#20304" )]
    [InlineData( "#gg0000" )]
    [InlineData( "#2a45" )]
    [InlineData( "# 20304" )]
    [InlineData( "#2030405" )]
    public void OtherTextIsNotAColour( string text ) => Assert.Null( ColorText.Parse( text ) );

    [Fact]
    public void ColoursAreWrittenLowerCaseWithTheAlphaOnlyWhenNotOpaque( )
    {
        Assert.Equal( "#ffd166", ColorText.Format( Color.FromRgb( 255, 209, 102 ) ) );
        Assert.Equal( "#ffd16680", ColorText.Format( Color.FromArgb( 128, 255, 209, 102 ) ) );
    }

    [AvaloniaFact]
    public void AValueGoesInWithoutBeingReportedAndEditsComeOut( )
    {
        var (window, field, reported) = Host( allowNone: true );
        field.Show( "#203040" );

        Assert.Empty( reported );
        Assert.Equal( "#203040", field.HexBox.Text );

        SettingsWindowTests.Type( field.HexBox, "#112233" );
        SettingsWindowTests.Type( field.HexBox, "#11223344" );

        Assert.Equal( ["#112233", "#11223344"], reported );
        window.Close( );
    }

    [AvaloniaFact]
    public void ABadHexValueIsFlaggedLiveAndStillReported( )
    {
        var (window, field, reported) = Host( allowNone: true );
        var message = Part<TextBlock>( field, ColorField.MessageSuffix );

        SettingsWindowTests.Type( field.HexBox, "#12" );

        Assert.Equal( ["#12"], reported );
        Assert.True( message.IsVisible );
        Assert.Equal( ConfiguratorText.English.Controls.ColorProblem, message.Text );

        SettingsWindowTests.Type( field.HexBox, "#123456" );
        Assert.NotEqual( ConfiguratorText.English.Controls.ColorProblem, message.Text );
        window.Close( );
    }

    [AvaloniaFact]
    public void ANamedColourSwatchSetsItsHexAndClosesTheFlyout( )
    {
        var (window, field, reported) = Host( allowNone: true );
        field.Popup.ShowAt( field );
        window.UpdateLayout( );

        Assert.Equal( SettingsCatalog.ColorNames, field.Swatches.Select( swatch => swatch.Name![(FieldName + ColorField.SwatchInfix).Length..] ) );
        Assert.Equal( "Orange", AutomationProperties.GetName( field.Swatches[4] ) );

        AboutWindowTests.Click( field.Swatches[4] );

        Assert.Equal( ["#ff9500"], reported );
        Assert.Equal( "#ff9500", field.HexBox.Text );
        Assert.False( field.Popup.IsOpen );
        window.Close( );
    }

    [AvaloniaFact]
    public void NoneClearsTheColourOnlyWhereTheSettingMayBeEmpty( )
    {
        var (window, field, reported) = Host( allowNone: true );
        field.Show( "#203040" );
        field.Popup.ShowAt( field );
        window.UpdateLayout( );

        AboutWindowTests.Click( Part<Button>( field, ColorField.NoneSuffix ) );

        Assert.Equal( [""], reported );
        Assert.Equal( "None", (( TextBlock ) Caption( field )).Text );
        window.Close( );

        var (required, without, _) = Host( allowNone: false );
        Assert.Throws<InvalidOperationException>( ( ) => Part<Button>( without, ColorField.NoneSuffix ) );
        required.Close( );
    }

    [AvaloniaFact]
    public void EscapeClosesTheFlyoutAndReturnsTheFocusToTheButton( )
    {
        var (window, field, _) = Host( allowNone: true );
        field.Popup.ShowAt( field );
        window.UpdateLayout( );
        Assert.True( field.HexBox.Focus( ) );

        Press( field.HexBox, Key.Escape );

        Assert.False( field.Popup.IsOpen );
        Assert.True( field.IsFocused );
        window.Close( );
    }

    [AvaloniaFact]
    public void TheButtonOpensTheFlyoutFromTheKeyboardAndEnterInTheHexFieldClosesIt( )
    {
        var (window, field, _) = Host( allowNone: true );
        Assert.True( field.Focus( NavigationMethod.Tab ) );

        window.KeyPress( Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null );
        window.UpdateLayout( );

        Assert.True( field.Popup.IsOpen );
        Assert.True( field.HexBox.Focus( ) );
        Press( field.HexBox, Key.Enter );
        Assert.False( field.Popup.IsOpen );
        window.Close( );
    }

    [AvaloniaFact]
    public void TheControlsHaveStableNamesAndAccessibleNames( )
    {
        var (window, field, _) = Host( allowNone: true );

        Assert.Equal( FieldName, field.Name );
        Assert.Equal( "Colour, None", AutomationProperties.GetName( field ) );
        Assert.Equal( FieldName + ColorField.HexSuffix, field.HexBox.Name );
        Assert.Equal( "Colour as hex", AutomationProperties.GetName( field.HexBox ) );
        Assert.Equal( "No colour", AutomationProperties.GetName( Part<Button>( field, ColorField.NoneSuffix ) ) );
        window.Close( );
    }

    [AvaloniaFact]
    public async Task TheBoardsColourAndPenColourUseTheFlyoutAndFollowAReload( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            document.Update( config => config with
            {
                Boards = new( ) { Templates = [new( ) { Id = "kanban", Name = "Kanban", Color = "#203040", Paper = "grid" }] }
            } );

            window.Rebuild( );
            EditorTests.SelectSection( window, ConfiguratorSections.Boards );
            BoardGalleryTestActions.Select( window, "kanban" );
            var color = AboutWindowTests.Find<ColorField>( window, BoardsNames.Template( 0, BoardsNames.Color ) );
            var pen = AboutWindowTests.Find<ColorField>( window, BoardsNames.Template( 0, BoardsNames.PenColor ) );
            Assert.Equal( "#203040", color.HexBox.Text );

            AboutWindowTests.Click( Swatch( pen, "yellow" ) );
            Assert.Equal( "#ffd60a", document.Config.Boards.Templates[0].PenColor );

            AboutWindowTests.Click( Part<Button>( pen, ColorField.NoneSuffix ) );
            Assert.Null( document.Config.Boards.Templates[0].PenColor );

            document.Update( config => config with
            {
                Boards = config.Boards with { Templates = [config.Boards.Templates[0] with { Color = "#102030" }] }
            } );

            window.Rebuild( );
            EditorTests.SelectSection( window, ConfiguratorSections.Boards );
            Assert.Equal( "#102030", AboutWindowTests.Find<ColorField>( window, BoardsNames.Template( 0, BoardsNames.Color ) ).HexBox.Text );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public void TheNameSaysTheColourAndTheChosenSwatchSaysSo( )
    {
        var (window, field, _) = Host( allowNone: true );
        var red = Swatch( field, "red" );
        Assert.Equal( "Colour, None", AutomationProperties.GetName( field ) );
        Assert.Equal( "Red", AutomationProperties.GetName( red ) );

        field.Show( ColorText.Format( ColorSwatches.Of( "red" ) ) );

        Assert.Equal( $"Colour, {field.Text}", AutomationProperties.GetName( field ) );
        Assert.Equal( "Red, chosen", AutomationProperties.GetName( red ) );
        window.Close( );
    }

    /// <summary>A key into a control inside the flyout, which the window's own key presses do not reach in a headless run.</summary>
    private static void Press( Control target, Key key ) =>
        target.RaiseEvent( new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key, Source = target } );

    private static (Window Window, ColorField Field, List<string> Reported) Host( bool allowNone )
    {
        var reported = new List<string>( );
        var field = new ColorField( ConfiguratorText.English.Controls, FieldName, "Colour", allowNone, reported.Add );
        var window = new Window { Content = field, Width = 400, Height = 300 };
        window.Show( );
        window.UpdateLayout( );

        return (window, field, reported);
    }

    private static T Part<T>( ColorField field, string suffix ) where T : Control =>
        AboutWindowTests.Find<T>( ( Control ) field.Popup.Content!, field.Name + suffix );

    private static Button Swatch( ColorField field, string name ) => Part<Button>( field, ColorField.SwatchInfix + name );

    private static Control Caption( ColorField field ) => ( Control ) (( Grid ) field.Content!).Children[1];
}
