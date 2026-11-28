using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.LogicalTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>The miniature-screen pickers in the Settings window: choosing, the keyboard, resets, hints and the chrome they draw.</summary>
public sealed class PositionPickerTests
{
    private static readonly string StatusBar = FieldNames.Of( ConfiguratorSections.Overlay, StatusBarNames.PositionKey );

    private static readonly string Badge = FieldNames.Of( ConfiguratorSections.Overlay, "floatingBadgePosition" );

    private static readonly string InputHud = FieldNames.Of( ConfiguratorSections.InputHud, "position" );

    private static readonly string PreviewName = FieldNames.Of( ToolbarLayoutSettings.Section, "position" );

    private static readonly ScreenChrome[] Others = [ScreenChrome.Toolbar, ScreenChrome.ZoomPill, ScreenChrome.InputHud, ScreenChrome.FloatingBadge];

    [AvaloniaFact]
    public async Task ChoosingACornerWritesItsValueEchoesItAndTheRowResetsToItsDefault( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            EditorTests.OpenSetting( window, ConfiguratorSections.Overlay, StatusBarNames.PositionKey );
            var echo = AboutWindowTests.Find<TextBlock>( window, StatusBar + PositionPicker.EchoSuffix );
            var modified = AboutWindowTests.Find<Ellipse>( window, FieldNames.Modified( StatusBar ) );
            var reset = AboutWindowTests.Find<Button>( window, FieldNames.Reset( StatusBar ) );
            var names = Places( window, StatusBar ).Select( AutomationProperties.GetName );
            Assert.Equal( new[] { "Top left", "Top right", "Bottom left", "Bottom right" }, names );
            Assert.Equal( ("Bottom left", false), (echo.Text, modified.IsVisible) );
            Assert.True( Place( window, StatusBar, "BottomLeft" ).IsChecked );

            AboutWindowTests.Click( Place( window, StatusBar, "TopRight" ) );

            Assert.Equal( BadgePosition.TopRight, document.Config.Overlay.StatusBarPosition );
            Assert.Equal( ("Top right", true), (echo.Text, modified.IsVisible) );
            Assert.Equal( new bool?[] { false, true, false, false }, Places( window, StatusBar ).Select( slot => slot.IsChecked ) );
            Assert.Equal( "Reset to default: Bottom left", ToolTip.GetTip( reset ) );

            AboutWindowTests.Click( reset );
            await AboutWindowTests.Settle( );

            Assert.Equal( BadgePosition.BottomLeft, document.Config.Overlay.StatusBarPosition );
            Assert.Equal( ("Bottom left", false), (echo.Text, modified.IsVisible) );
            Assert.Same( Place( window, StatusBar, "BottomLeft" ), window.FocusManager!.GetFocusedElement( ) );
        } );
    }

    [AvaloniaFact]
    public async Task ArrowsMoveBetweenTheInputHudsSixPlacesAndOnlyEnterOrSpaceChooses( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            var echo = AboutWindowTests.Find<TextBlock>( window, InputHud + PositionPicker.EchoSuffix );
            Assert.Equal( new[] { "TopLeft", "TopCenter", "TopRight", "BottomLeft", "BottomCenter", "BottomRight" }, Tokens( window, InputHud ) );
            Assert.True( Place( window, InputHud, "BottomCenter" ).Focus( NavigationMethod.Tab ) );

            Press( window, Key.Right );
            Assert.Equal( (HudPlace( "BottomRight" ), InputHudPosition.BottomCenter), (Focused( window ), document.Config.InputHud.Position) );
            Press( window, Key.Up );
            Press( window, Key.Up );
            Press( window, Key.Left );
            Assert.Equal( (HudPlace( "TopCenter" ), "Bottom centre"), (Focused( window ), echo.Text) );

            Press( window, Key.Enter );
            Assert.Equal( (InputHudPosition.TopCenter, "Top centre"), (document.Config.InputHud.Position, echo.Text) );

            Press( window, Key.Down );
            Press( window, Key.Left );
            window.KeyPress( Key.Space, RawInputModifiers.None, PhysicalKey.Space, null );
            window.KeyRelease( Key.Space, RawInputModifiers.None, PhysicalKey.Space, null );
            Assert.Equal( InputHudPosition.BottomLeft, document.Config.InputHud.Position );
            Assert.Equal( HudPlace( "BottomLeft" ), Focused( window ) );
            await Task.CompletedTask;
        }, section: ConfiguratorSections.InputHud );
    }

    [AvaloniaFact]
    public async Task TabStopsOnceAtTheChosenPlaceAndComesBackToIt( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            Assert.True( AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( ConfiguratorSections.InputHud, ConfiguratorSections.Enabled ) )
                .Focus( NavigationMethod.Tab ) );

            Press( window, Key.Tab );
            Assert.Equal( HudPlace( "BottomCenter" ), Focused( window ) );

            Press( window, Key.Right );
            Press( window, Key.Tab );
            Assert.Equal( FieldNames.Of( ConfiguratorSections.InputHud, "showMouse" ), Focused( window ) );

            window.KeyPress( Key.Tab, RawInputModifiers.Shift, PhysicalKey.Tab, null );
            Assert.Equal( HudPlace( "BottomCenter" ), Focused( window ) );
            Assert.Equal( InputHudPosition.BottomCenter, document.Config.InputHud.Position );
            await Task.CompletedTask;
        }, section: ConfiguratorSections.InputHud );
    }

    [AvaloniaFact]
    public async Task APlaceThatSharesTheZoomPillsCornerSaysItMovesAside( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            EditorTests.SelectSection( window, ConfiguratorSections.Overlay );
            var hint = AboutWindowTests.Find<TextBlock>( window, StatusBar + PositionPicker.HintSuffix );
            var corner = Place( window, StatusBar, "BottomRight" );
            Assert.Equal( "Moves aside for the zoom pill.", AutomationProperties.GetHelpText( corner ) );
            Assert.Null( AutomationProperties.GetHelpText( Place( window, StatusBar, "BottomLeft" ) ) );
            Assert.Equal( "Moves aside for the zoom pill.", AutomationProperties.GetHelpText( Place( window, Badge, "BottomRight" ) ) );
            Assert.False( hint.IsVisible );

            AboutWindowTests.Click( corner );
            Assert.Equal( (true, "Moves aside for the zoom pill."), (hint.IsVisible, hint.Text) );

            AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( ConfiguratorSections.Overlay, "showZoomPill" ) ).IsChecked = false;
            Assert.False( hint.IsVisible );
            Assert.Null( AutomationProperties.GetHelpText( corner ) );

            EditorTests.SelectSection( window, ConfiguratorSections.InputHud );
            Assert.Equal( "Moves aside for the toolbar.", AutomationProperties.GetHelpText( Place( window, InputHud, "TopCenter" ) ) );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task TheScreensDrawTheOtherChromeFromTheDraftAndFollowEditsOnOtherRows( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            EditorTests.SelectSection( window, ConfiguratorSections.Overlay );
            var toolbar = Ghost( window, StatusBar, ScreenChrome.Toolbar );
            Assert.Equal( new[] { true, true, false, false }, Shown( window, StatusBar ) );
            Assert.Equal( PositionMiniature.Toolbar( 0.5f, 0, ToolbarDisplay.Full ).X, Canvas.GetLeft( toolbar ) );

            EditorTests.SelectSection( window, ToolbarLayoutSettings.Section );
            AboutWindowTests.Find<Slider>( window, FieldNames.Of( ToolbarLayoutSettings.Section, "positionX" ) ).Value = 0;
            Assert.Equal( PositionMiniature.Margin, Canvas.GetLeft( toolbar ) );

            EditorTests.SelectSection( window, ConfiguratorSections.InputHud );
            AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( ConfiguratorSections.InputHud, ConfiguratorSections.Enabled ) ).IsChecked = true;
            EditorTests.SelectSection( window, ConfiguratorSections.Overlay );
            AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( ConfiguratorSections.Overlay, "showZoomPill" ) ).IsChecked = false;
            AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( ConfiguratorSections.Overlay, "floatingBadgeAlways" ) ).IsChecked = true;
            Assert.Equal( new[] { true, false, true, true }, Shown( window, StatusBar ) );

            EditorTests.SelectSection( window, ConfiguratorSections.InputHud );
            AboutWindowTests.Click( Place( window, InputHud, "TopRight" ) );
            EditorTests.SelectSection( window, ConfiguratorSections.Overlay );
            var hud = Ghost( window, StatusBar, ScreenChrome.InputHud );
            Assert.Equal( PositionMiniature.Place( ScreenChrome.InputHud, PickerPlaces.TopRight ).X, Canvas.GetLeft( hud ) );
            Assert.True( Ghost( window, Badge, ScreenChrome.StatusBar ).IsVisible );

            AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( ConfiguratorSections.Overlay, "showStatusBar" ) ).IsChecked = false;
            Assert.False( Ghost( window, Badge, ScreenChrome.StatusBar ).IsVisible );
            Assert.Equal( "Zoom pill", AutomationProperties.GetName( Ghost( window, StatusBar, ScreenChrome.ZoomPill ) ) );
            Assert.Equal( (InputHudPosition.TopRight, true), (document.Config.InputHud.Position, document.Config.InputHud.Enabled) );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task APageResetReturnsEveryPickerOnItToItsDefault( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            EditorTests.SelectSection( window, ConfiguratorSections.Overlay );
            AboutWindowTests.Click( Place( window, StatusBar, "TopRight" ) );
            AboutWindowTests.Click( Place( window, Badge, "BottomRight" ) );
            Assert.Equal( (BadgePosition.TopRight, BadgePosition.BottomRight),
                (document.Config.Overlay.StatusBarPosition, document.Config.Overlay.FloatingBadgePosition) );

            var reset = EditorNames.ResetPage( ConfiguratorSections.Overlay );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, reset ) );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, reset + ResetPrompt.ConfirmSuffix ) );

            Assert.Equal( (BadgePosition.BottomLeft, BadgePosition.TopLeft),
                (document.Config.Overlay.StatusBarPosition, document.Config.Overlay.FloatingBadgePosition) );
            Assert.True( Place( window, StatusBar, "BottomLeft" ).IsChecked );
            Assert.True( Place( window, Badge, "TopLeft" ).IsChecked );
            Assert.Equal( "Top left", AboutWindowTests.Find<TextBlock>( window, Badge + PositionPicker.EchoSuffix ).Text );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task TheSlidersMoveTheToolbarOnItsPreview( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            EditorTests.OpenSetting( window, ToolbarLayoutSettings.Section, "positionX" );
            var preview = AboutWindowTests.Find<ToolbarPositionPreview>( window, PreviewName );
            Assert.Equal( "Position preview", AutomationProperties.GetName( preview ) );
            Assert.Equal( PositionMiniature.Toolbar( 0.5f, 0, ToolbarDisplay.Full ).TopLeft, TopLeft( preview.Toolbar ) );

            AboutWindowTests.Find<Slider>( window, FieldNames.Of( ToolbarLayoutSettings.Section, "positionX" ) ).Value = 100;
            AboutWindowTests.Find<Slider>( window, FieldNames.Of( ToolbarLayoutSettings.Section, "positionY" ) ).Value = 40;

            Assert.Equal( PositionMiniature.Toolbar( 1, 0.4f, ToolbarDisplay.Full ).TopLeft, TopLeft( preview.Toolbar ) );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task DraggingTheToolbarSetsBothSlidersInWholePercentsAndStaysOnTheScreen( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            EditorTests.OpenSetting( window, ToolbarLayoutSettings.Section, "positionX" );
            var preview = AboutWindowTests.Find<ToolbarPositionPreview>( window, PreviewName );
            var x = AboutWindowTests.Find<Slider>( window, FieldNames.Of( ToolbarLayoutSettings.Section, "positionX" ) );
            var y = AboutWindowTests.Find<Slider>( window, FieldNames.Of( ToolbarLayoutSettings.Section, "positionY" ) );
            PageScroll.BringIntoView( preview );
            window.UpdateLayout( );
            var start = preview.Toolbar.TranslatePoint( new Point( 10, 8 ), window )!.Value;

            window.MouseDown( start, MouseButton.Left );
            window.MouseMove( start + new Vector( -500, 500 ) );
            Assert.Equal( (0f, 1f), (document.Config.Toolbar.PositionX, document.Config.Toolbar.PositionY) );
            Assert.Equal( (0, 100), (x.Value, y.Value) );

            window.MouseMove( start + new Vector( 36, 0 ) );
            window.MouseUp( start + new Vector( 36, 0 ), MouseButton.Left );
            Assert.Equal( (0.75f, 0f), (document.Config.Toolbar.PositionX, document.Config.Toolbar.PositionY) );
            Assert.Equal( (75, 0), (x.Value, y.Value) );

            window.MouseMove( start + new Vector( -36, 40 ) );
            Assert.Equal( (0.75f, 0f), (document.Config.Toolbar.PositionX, document.Config.Toolbar.PositionY) );
            var modified = FieldNames.Modified( FieldNames.Of( ToolbarLayoutSettings.Section, "positionX" ) );
            Assert.True( AboutWindowTests.Find<Ellipse>( window, modified ).IsVisible );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task APressOnTheEmptyScreenBringsTheToolbarsCentreThere( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            EditorTests.OpenSetting( window, ToolbarLayoutSettings.Section, "positionX" );
            var preview = AboutWindowTests.Find<ToolbarPositionPreview>( window, PreviewName );
            PageScroll.BringIntoView( preview );
            window.UpdateLayout( );
            var corner = preview.TranslatePoint( new Point( PositionMiniature.Width - 12, PositionMiniature.Height - 12 ), window )!.Value;

            window.MouseDown( corner, MouseButton.Left );
            window.MouseUp( corner, MouseButton.Left );

            Assert.Equal( (1f, 1f), (document.Config.Toolbar.PositionX, document.Config.Toolbar.PositionY) );
            await Task.CompletedTask;
        } );
    }

    private static RadioButton Place( Window window, string picker, string token )
    {
        var name = picker + PositionPicker.PlaceInfix + token;

        return AboutWindowTests.Find<RadioButton>( window, name );
    }

    private static RadioButton[] Places( Window window, string picker ) => AboutWindowTests
        .Find<PositionPicker>( window, picker )
        .GetLogicalDescendants( )
        .OfType<RadioButton>( )
        .ToArray( );

    private static string[] Tokens( Window window, string picker ) => Places( window, picker )
        .Select( slot => slot.Name![(picker + PositionPicker.PlaceInfix).Length..] )
        .ToArray( );

    private static Control Ghost( Window window, string picker, ScreenChrome kind )
    {
        var name = picker + MiniatureScreen.GhostInfix + kind;

        return AboutWindowTests.Find<Control>( window, name );
    }

    /// <summary>Whether the toolbar, the zoom pill, the input HUD and the badge show on a picker's screen.</summary>
    private static bool[] Shown( Window window, string picker ) => [.. Others.Select( kind => Ghost( window, picker, kind ).IsVisible )];

    private static Point TopLeft( Control control ) => new( Canvas.GetLeft( control ), Canvas.GetTop( control ) );

    private static string HudPlace( string token ) => InputHud + PositionPicker.PlaceInfix + token;

    private static string? Focused( Window window ) => (window.FocusManager!.GetFocusedElement( ) as Control)?.Name;

    private static void Press( Window window, Key key ) => window.KeyPress( key, RawInputModifiers.None, Physical( key ), null );

    private static PhysicalKey Physical( Key key ) => key switch
    {
        Key.Left => PhysicalKey.ArrowLeft,
        Key.Right => PhysicalKey.ArrowRight,
        Key.Up => PhysicalKey.ArrowUp,
        Key.Down => PhysicalKey.ArrowDown,
        Key.Enter => PhysicalKey.Enter,
        _ => PhysicalKey.Tab
    };
}
