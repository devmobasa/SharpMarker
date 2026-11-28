using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using Avalonia.Media.TextFormatting;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class SettingsImeSelectionTests
{
    [AvaloniaTheory]
    [InlineData( UiLanguageNames.English, false )]
    [InlineData( UiLanguageNames.English, true )]
    [InlineData( UiLanguageNames.SimplifiedChinese, false )]
    [InlineData( UiLanguageNames.SimplifiedChinese, true )]
    public async Task CompositionDeletesSelectionBeforeShapingAndCommitCanBeUndone( string language, bool reversed )
    {
        await WithField( language, ( window, document, box, client, presenter ) =>
        {
            box.SelectionStart = reversed ? 4 : 2;
            box.SelectionEnd = reversed ? 2 : 4;
            client.SetPreeditText( "zhong", 2 );
            Assert.Equal( "abcd", box.Text );

            SettingsWindowTests.EndFrame( );
            window.UpdateLayout( );
            Assert.Equal( "abcd", document.Config.RenderProfiles.Profiles[0].Name );
            Assert.Equal( "abzhongcd", DisplayedText( presenter ) );
            Assert.Equal( 2, box.CaretIndex );
            Assert.Equal( 2, presenter.SelectionStart );
            Assert.Equal( presenter.SelectionStart, presenter.SelectionEnd );
            Assert.Equal( new TextSelection( 2, 2 ), client.Selection );

            client.SetPreeditText( "中", 1 );
            window.UpdateLayout( );
            Assert.Equal( "ab中cd", DisplayedText( presenter ) );
            Assert.Equal( "abcd", box.Text );

            client.SetPreeditText( "", 0 );
            window.KeyTextInput( "中" );
            window.UpdateLayout( );
            Assert.Equal( "ab中cd", DisplayedText( presenter ) );
            Assert.Equal( "ab中cd", document.Config.RenderProfiles.Profiles[0].Name );

            window.KeyPress( Key.Z, RawInputModifiers.Control, PhysicalKey.Z, null );
            Assert.Equal( "abcd", box.Text );
            window.KeyPress( Key.Z, RawInputModifiers.Control, PhysicalKey.Z, null );
            Assert.Equal( "abXYcd", box.Text );
            Assert.Equal( "abXYcd", document.Config.RenderProfiles.Profiles[0].Name );
        } );
    }

    [AvaloniaTheory]
    [InlineData( UiLanguageNames.English, null )]
    [InlineData( UiLanguageNames.SimplifiedChinese, "" )]
    public async Task CancellingCompositionLeavesTheSelectionDeleted( string language, string? cancelled )
    {
        await WithField( language, ( window, document, box, client, presenter ) =>
        {
            box.SelectAll( );
            client.SetPreeditText( cancelled, 0 );
            Assert.Equal( "abXYcd", box.Text );
            Assert.NotEqual( box.SelectionStart, box.SelectionEnd );

            client.SetPreeditText( "取消" );
            window.UpdateLayout( );
            Assert.Equal( "", box.Text );
            Assert.Equal( "取消", DisplayedText( presenter ) );
            Assert.Equal( presenter.SelectionStart, presenter.SelectionEnd );

            client.SetPreeditText( cancelled, 0 );
            SettingsWindowTests.EndFrame( );
            window.UpdateLayout( );
            Assert.Equal( "", box.Text );
            Assert.True( string.IsNullOrEmpty( presenter.PreeditText ) );
            // Avalonia shapes a space to retain the empty line's height; it contains none of the deleted text.
            Assert.Equal( " ", DisplayedText( presenter ) );
            Assert.Equal( "", document.Config.RenderProfiles.Profiles[0].Name );
            window.KeyPress( Key.Z, RawInputModifiers.Control, PhysicalKey.Z, null );
            Assert.Equal( "abXYcd", box.Text );
        } );
    }

    [AvaloniaTheory]
    [InlineData( UiLanguageNames.English )]
    [InlineData( UiLanguageNames.SimplifiedChinese )]
    public async Task CompositionWithoutSelectionKeepsTheTextAndCaretInsertionPoint( string language )
    {
        await WithField( language, ( window, document, box, client, presenter ) =>
        {
            client.Selection = new TextSelection( 2, 2 );
            client.SetPreeditText( "中", 1 );
            window.UpdateLayout( );
            Assert.Equal( "ab中XYcd", DisplayedText( presenter ) );
            Assert.Equal( "abXYcd", client.SurroundingText );
            Assert.Equal( "abXYcd", document.Config.RenderProfiles.Profiles[0].Name );
            Assert.Equal( new TextSelection( 2, 2 ), client.Selection );

            client.SetPreeditText( null, null );
            window.UpdateLayout( );
            Assert.Equal( "abXYcd", DisplayedText( presenter ) );
            window.KeyTextInput( "中" );
            Assert.Equal( "ab中XYcd", document.Config.RenderProfiles.Profiles[0].Name );
        } );
    }

    [AvaloniaFact]
    public async Task CompositionAlsoReplacesSelectionInANestedNumericTextBoxOnALaterPage( )
    {
        await SettingsWindowTests.WithText( ConfiguratorText.English, async ( window, document, _ ) =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
            var number = AboutWindowTests.Find<NumericUpDown>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "defaultThickness" ) );
            number.Value = 12;
            window.UpdateLayout( );
            var box = Assert.Single( number.GetVisualDescendants( ).OfType<TextBox>( ) );
            Assert.True( box.Focus( ) );
            Assert.Equal( "12", box.Text );
            box.SelectionStart = 0;
            box.SelectionEnd = 1;

            var client = RequestClient( box );
            client.SetPreeditText( "3", 1 );
            Assert.Equal( "2", box.Text );
            SettingsWindowTests.EndFrame( );
            window.UpdateLayout( );
            var presenter = Assert.Single( box.GetVisualDescendants( ).OfType<TextPresenter>( ) );
            Assert.Equal( "32", DisplayedText( presenter ) );
            Assert.Equal( presenter.SelectionStart, presenter.SelectionEnd );

            client.SetPreeditText( "", 0 );
            window.KeyTextInput( "3" );
            Assert.Equal( 32, document.Config.Drawing.DefaultThickness );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaTheory]
    [InlineData( UiLanguageNames.English )]
    [InlineData( UiLanguageNames.SimplifiedChinese )]
    public async Task CompositionInTheFontSearchPopupReplacesSelectionAndPreservesUndo( string language )
    {
        var text = ConfiguratorLanguages.Shipped.Resolve( language, new( ) );
        await SettingsWindowTests.WithText( text, async ( window, _, _ ) =>
        {
            EditorTests.OpenSetting( window, SettingsCatalogNames.Drawing, "fontFamily" );
            var font = FontPopoverTests.Field( window, FieldNames.Of( SettingsCatalogNames.Drawing, "fontFamily" ) );
            font.Button.BringIntoView( );
            window.UpdateLayout( );
            await AboutWindowTests.Settle( );

            var headless = Assert.IsType<TestApplication>( Application.Current ).HeadlessOptions;
            var overlayPopups = headless.OverlayPopups;
            headless.OverlayPopups = false;
            try
            {
                var box = FontPopoverTests.Open( font );
                await AboutWindowTests.Settle( );
                Assert.True( box.IsFocused );
                var popup = TopLevel.GetTopLevel( box );
                Assert.NotNull( popup );
                Assert.NotSame( window, popup );
                popup.KeyTextInput( "abXYcd" );
                Assert.Equal( "abXYcd", box.Text );
                box.SelectionStart = 2;
                box.SelectionEnd = 4;

                var client = RequestClient( box );
                client.SetPreeditText( "中", 1 );
                Assert.Equal( "abcd", box.Text );
                popup.UpdateLayout( );
                var presenter = Assert.Single( box.GetVisualDescendants( ).OfType<TextPresenter>( ) );
                Assert.Equal( "ab中cd", DisplayedText( presenter ) );
                Assert.Equal( 2, box.CaretIndex );
                Assert.Equal( presenter.SelectionStart, presenter.SelectionEnd );

                client.SetPreeditText( "", 0 );
                Assert.Equal( "abcd", box.Text );
                popup.KeyTextInput( "中" );
                Assert.Equal( "ab中cd", box.Text );
                popup.KeyPress( Key.Z, RawInputModifiers.Control, PhysicalKey.Z, null );
                Assert.Equal( "abcd", box.Text );
                popup.KeyPress( Key.Z, RawInputModifiers.Control, PhysicalKey.Z, null );
                Assert.Equal( "abXYcd", box.Text );
            }
            finally
            {
                font.Popup.Hide( );
                headless.OverlayPopups = overlayPopups;
            }
        } );
    }

    private static async Task WithField( string language,
        Action<EditorWindow, ConfigurationDocument, TextBox, TextInputMethodClient, TextPresenter> test )
    {
        var text = ConfiguratorLanguages.Shipped.Resolve( language, new( ) );
        await SettingsWindowTests.WithText( text, async ( window, document, _ ) =>
        {
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, "profile_add" ) );
            var box = AboutWindowTests.Find<TextBox>( window, "profile_0_name" );
            box.BringIntoView( );
            window.UpdateLayout( );
            var point = box.TranslatePoint( new Point( box.Bounds.Width / 2, box.Bounds.Height / 2 ), window )!.Value;
            window.MouseDown( point, MouseButton.Left );
            window.MouseUp( point, MouseButton.Left );
            box.SelectAll( );
            window.KeyTextInput( "abXYcd" );
            Assert.True( box.IsFocused );

            var client = RequestClient( box );
            Assert.Same( client, RequestClient( box ) );

            var presenter = Assert.Single( box.GetVisualDescendants( ).OfType<TextPresenter>( ) );
            test( window, document, box, client, presenter );
            await Task.CompletedTask;
        }, section: "renderProfiles" );
    }

    private static TextInputMethodClient RequestClient( TextBox box )
    {
        var requested = new TextInputMethodClientRequestedEventArgs { RoutedEvent = InputElement.TextInputMethodClientRequestedEvent };
        box.RaiseEvent( requested );

        return Assert.IsAssignableFrom<TextInputMethodClient>( requested.Client );
    }

    private static string DisplayedText( TextPresenter presenter ) => string.Concat( presenter.TextLayout.TextLines
        .SelectMany( line => line.TextRuns )
        .OfType<ShapedTextRun>( )
        .Select( run => run.Text.ToString( ) ) );
}
