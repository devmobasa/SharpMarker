using System.Globalization;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>Modified markers, row resets, and the page and window resets that ask first.</summary>
public sealed class SettingsResetWindowTests
{
    private static readonly AppConfig Defaults = new( );

    private static T Find<T>( Window window, string name ) where T : Control => AboutWindowTests.Find<T>( window, name );

    private static string? Focused( Window window ) => (window.FocusManager!.GetFocusedElement( ) as Control)?.Name;

    private static string Tip( Control control ) => ( string ) ToolTip.GetTip( control )!;

    private static void Thicken( Window window, double value = 12 ) =>
        Find<NumericUpDown>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "defaultThickness" ) ).Value = ( decimal ) value;

    [AvaloniaFact]
    public async Task ARowShowsAnAccentDotAndAResetButtonOnlyWhileItDiffersFromTheDefault( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
            var dot = Find<Control>( window, FieldNames.Modified( FieldNames.Of( SettingsCatalogNames.Drawing, "defaultThickness" ) ) );
            var reset = Find<Button>( window, FieldNames.Reset( FieldNames.Of( SettingsCatalogNames.Drawing, "defaultThickness" ) ) );
            Assert.False( dot.IsVisible );
            Assert.False( reset.IsVisible );

            Thicken( window );

            Assert.True( dot.IsVisible );
            Assert.True( reset.IsVisible );
            Assert.Equal( "Modified", AutomationProperties.GetName( dot ) );
            Assert.Contains( "Default thickness", AutomationProperties.GetName( reset ), StringComparison.Ordinal );

            Thicken( window, Defaults.Drawing.DefaultThickness );
            SettingsWindowTests.EndFrame( );
            Assert.False( dot.IsVisible );
            Assert.False( reset.IsVisible );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task EditingOrResettingASettingKeepsTheBindingOrder( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            CommandId[] order = [new( "tool.shape-pen" ), new( CommandIds.ToolPen )];
            document.Update( config => config with
            {
                Keybindings = config.Keybindings.Add( order[0], ["Ctrl+9"] ).Add( order[1], ["Ctrl+9"] ),
                KeybindingOrder = [.. order]
            } );
            EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );

            Thicken( window );
            Assert.Equal( order, document.Config.KeybindingOrder );

            AboutWindowTests.Click( Find<Button>( window, FieldNames.Reset( FieldNames.Of( SettingsCatalogNames.Drawing, "defaultThickness" ) ) ) );
            Assert.Equal( order, document.Config.KeybindingOrder );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task LeavingKeybindingsWithdrawsItsResetQuestionAndEscapeHandler( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            document.Update( config => config with { Keybindings = config.Keybindings.Add( new( CommandIds.ToolPen ), ["Ctrl+Alt+9"] ) } );
            EditorTests.SelectSection( window, ConfiguratorSections.Keybindings );
            KeybindingMenuTestActions.ResetAll( window );
            Assert.True( Find<Control>( window, KeybindingNames.ResetQuestion ).IsEffectivelyVisible );

            EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
            var handled = false;
            window.AddHandler( InputElement.KeyDownEvent, ( _, args ) => handled = args.Handled, Avalonia.Interactivity.RoutingStrategies.Bubble, true );
            window.KeyPress( Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null );
            Assert.False( handled );

            EditorTests.SelectSection( window, ConfiguratorSections.Keybindings );
            Assert.False( Find<Control>( window, KeybindingNames.ResetQuestion ).IsEffectivelyVisible );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task TheResetTooltipNamesTheDefaultTheWayTheControlShowsIt( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
            var thickness = Defaults.Drawing.DefaultThickness.ToString( CultureInfo.InvariantCulture );
            Assert.Equal( "Reset to default: " + thickness + " px",
                Tip( Find<Button>( window, FieldNames.Reset( FieldNames.Of( SettingsCatalogNames.Drawing, "defaultThickness" ) ) ) ) );

            Assert.Equal( "Reset to default: Red",
                Tip( Find<Button>( window, FieldNames.Reset( FieldNames.Of( SettingsCatalogNames.Drawing, "defaultColor" ) ) ) ) );

            EditorTests.SelectSection( window, ConfiguratorSections.Overlay );
            Assert.Equal( "Reset to default: On", Tip( Find<Button>( window,
                FieldNames.Reset( FieldNames.Of( ConfiguratorSections.Overlay, "showStatusBar" ) ) ) ) );
            Assert.Equal( "Reset to default: Off", Tip( Find<Button>( window,
                FieldNames.Reset( FieldNames.Of( ConfiguratorSections.Overlay, "floatingBadgeAlways" ) ) ) ) );
            Assert.Equal( "Reset to default: empty", Tip( Find<Button>( window,
                FieldNames.Reset( FieldNames.Of( ConfiguratorSections.Overlay, "preferredOutput" ) ) ) ) );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task ARowResetPutsTheDefaultBackInTheDraftOnly( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
            var number = Find<NumericUpDown>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "defaultThickness" ) );
            Thicken( window );
            Find<ComboBox>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "defaultColor" ) ).SelectedItem = "blue";
            Assert.True( document.Dirty );

            AboutWindowTests.Click( Find<Button>( window, FieldNames.Reset( FieldNames.Of( SettingsCatalogNames.Drawing, "defaultThickness" ) ) ) );

            Assert.Equal( Defaults.Drawing.DefaultThickness, document.Config.Drawing.DefaultThickness );
            Assert.Equal( Defaults.Drawing.DefaultThickness, ( float ) number.Value! );
            Assert.Equal( "blue", Find<ComboBox>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "defaultColor" ) ).SelectedItem );
            Assert.True( document.Dirty );
            Assert.True( number.IsKeyboardFocusWithin );

            AboutWindowTests.Click( Find<Button>( window, FieldNames.Reset( FieldNames.Of( SettingsCatalogNames.Drawing, "defaultColor" ) ) ) );
            SettingsWindowTests.EndFrame( );
            Assert.False( document.Dirty );
            Assert.Equal( ConfiguratorText.English.Editor.Saved, Find<TextBlock>( window, EditorNames.SaveState ).Text );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task TheBoardsPageMarksAndResetsItsStartBoardAndBoardLimit( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            EditorTests.SelectSection( window, ConfiguratorSections.Boards );
            Assert.False( Find<Control>( window, FieldNames.Modified( FieldNames.Of( ConfiguratorSections.Boards, BoardKeys.Start ) ) ).IsVisible );
            Assert.False( Find<Control>( window, FieldNames.Modified( FieldNames.Of( ConfiguratorSections.Boards, BoardKeys.MaxCount ) ) ).IsVisible );
            Assert.False( Find<Button>( window, EditorNames.ResetPage( ConfiguratorSections.Boards ) ).IsEnabled );

            Find<NumericUpDown>( window, FieldNames.Of( ConfiguratorSections.Boards, BoardKeys.MaxCount ) ).Value = 30;
            document.Update( config => config with { Boards = config.Boards with { Start = "blackboard" } } );
            window.Rebuild( );
            window.UpdateLayout( );

            Assert.Equal( "Reset to default: 24", Tip( Find<Button>( window,
                FieldNames.Reset( FieldNames.Of( ConfiguratorSections.Boards, BoardKeys.MaxCount ) ) ) ) );
            Assert.Equal( "Reset to default: The default mode's board",
                Tip( Find<Button>( window, FieldNames.Reset( FieldNames.Of( ConfiguratorSections.Boards, BoardKeys.Start ) ) ) ) );
            Assert.True( Find<Control>( window, FieldNames.Modified( FieldNames.Of( ConfiguratorSections.Boards, BoardKeys.Start ) ) ).IsVisible );

            AboutWindowTests.Click( Find<Button>( window, FieldNames.Reset( FieldNames.Of( ConfiguratorSections.Boards, BoardKeys.Start ) ) ) );
            SettingsWindowTests.EndFrame( );
            Assert.Null( document.Config.Boards.Start );
            Assert.False( Find<Control>( window, FieldNames.Modified( FieldNames.Of( ConfiguratorSections.Boards, BoardKeys.Start ) ) ).IsVisible );
            Assert.True( Find<Control>( window, FieldNames.Modified( FieldNames.Of( ConfiguratorSections.Boards, BoardKeys.MaxCount ) ) ).IsVisible );

            AboutWindowTests.Click( Find<Button>( window, EditorNames.ResetPage( ConfiguratorSections.Boards ) ) );
            Assert.Equal( "Reset 1 setting?", Find<TextBlock>( window,
                EditorNames.ResetPage( ConfiguratorSections.Boards ) + ResetPrompt.QuestionSuffix ).Text );
            AboutWindowTests.Click( Find<Button>( window, EditorNames.ResetPage( ConfiguratorSections.Boards ) + ResetPrompt.ConfirmSuffix ) );
            Assert.Equal( Defaults.Boards.MaxCount, document.Config.Boards.MaxCount );
            Assert.Equal( Defaults.Boards.MaxCount, ( int ) Find<NumericUpDown>( window,
                FieldNames.Of( ConfiguratorSections.Boards, BoardKeys.MaxCount ) ).Value! );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task ResetThisPageIsDisabledAtTheDefaultsAndAsksBeforeResettingOnlyThatPage( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
            var trigger = Find<Button>( window, EditorNames.ResetPage( "drawing" ) );
            Assert.Equal( "Reset this page", trigger.Content );
            Assert.False( trigger.IsEnabled );

            Thicken( window );
            Find<NumericUpDown>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "fontSize" ) ).Value = 30;
            document.Update( config => config with { Overlay = config.Overlay with { ShowStatusBar = false } } );
            Assert.True( trigger.IsEnabled );

            AboutWindowTests.Click( trigger );

            Assert.Equal( "Reset 2 settings?", Find<TextBlock>( window, EditorNames.ResetPage( "drawing" ) + ResetPrompt.QuestionSuffix ).Text );
            Assert.Equal( EditorNames.ResetPage( "drawing" ) + ResetPrompt.CancelSuffix, Focused( window ) );
            Assert.Equal( 12, document.Config.Drawing.DefaultThickness );

            AboutWindowTests.Click( Find<Button>( window, EditorNames.ResetPage( "drawing" ) + ResetPrompt.ConfirmSuffix ) );

            Assert.Equal( 0, SettingsDefaults.Count( new ConfigSnapshot( document.Config ), SettingsCatalogNames.Drawing ) );
            Assert.False( document.Config.Overlay.ShowStatusBar );
            Assert.False( Find<Button>( window, EditorNames.ResetPage( "drawing" ) ).IsEnabled );
            Assert.True( document.Dirty );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task CancelEscapeAnEditOrLeavingThePageWithdrawsTheQuestion( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
            Thicken( window );
            var question = Find<TextBlock>( window, EditorNames.ResetPage( "drawing" ) + ResetPrompt.QuestionSuffix );
            var trigger = Find<Button>( window, EditorNames.ResetPage( "drawing" ) );

            AboutWindowTests.Click( trigger );
            Assert.True( question.IsEffectivelyVisible );
            AboutWindowTests.Click( Find<Button>( window, EditorNames.ResetPage( "drawing" ) + ResetPrompt.CancelSuffix ) );
            Assert.False( question.IsEffectivelyVisible );
            Assert.True( trigger.IsEffectivelyVisible );
            Assert.Equal( 12, document.Config.Drawing.DefaultThickness );

            AboutWindowTests.Click( trigger );
            window.KeyPress( Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null );
            Assert.False( question.IsEffectivelyVisible );

            AboutWindowTests.Click( trigger );
            Find<NumericUpDown>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "fontSize" ) ).Value = 30;
            Assert.False( question.IsEffectivelyVisible );

            AboutWindowTests.Click( trigger );
            Assert.True( question.IsEffectivelyVisible );
            EditorTests.SelectSection( window, SettingsCatalogNames.Toolbar );
            EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
            Assert.False( question.IsEffectivelyVisible );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task TheWindowResetAsksFirstAndDiscardUndoesIt( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            document.Update( config => config with { Toolbar = config.Toolbar with { Visible = false } } );
            Assert.True( await document.SaveAsync( ) );
            document.Update( config => config with { Drawing = config.Drawing with { DefaultThickness = 12 } } );
            window.Rebuild( );

            AboutWindowTests.Click( Find<Button>( window, EditorNames.ResetAll ) );

            Assert.Equal( "Reset 2 settings?", Find<TextBlock>( window, EditorNames.ResetAll + ResetPrompt.QuestionSuffix ).Text );
            Assert.Equal( EditorNames.ResetAll + ResetPrompt.CancelSuffix, Focused( window ) );
            Assert.Equal( 12, document.Config.Drawing.DefaultThickness );
            window.KeyPress( Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null );
            Assert.False( Find<TextBlock>( window, EditorNames.ResetAll + ResetPrompt.QuestionSuffix ).IsEffectivelyVisible );
            Assert.Equal( 12, document.Config.Drawing.DefaultThickness );

            AboutWindowTests.Click( Find<Button>( window, EditorNames.ResetAll ) );
            AboutWindowTests.Click( Find<Button>( window, EditorNames.ResetAll + ResetPrompt.ConfirmSuffix ) );
            Assert.True( SettingsDefaults.CountAll( new ConfigSnapshot( document.Config ) ) == 0 );
            Assert.True( document.Dirty );

            AboutWindowTests.Click( Find<Button>( window, EditorNames.Discard ) );
            await AboutWindowTests.Settle( );
            for ( var attempt = 0; attempt < 200 && document.Dirty; attempt++ )
            {
                await Task.Delay( 10, TestContext.Current.CancellationToken );
            }

            Assert.False( document.Dirty );
            Assert.False( document.Config.Toolbar.Visible );
        } );
    }

    [AvaloniaFact]
    public async Task TheWindowResetIsDisabledWhenEverythingIsAtItsDefault( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            var reset = Find<Button>( window, EditorNames.ResetAll );
            Assert.False( reset.IsEnabled );

            document.Update( config => config with { Drawing = config.Drawing with { DefaultThickness = 12 } } );
            window.Rebuild( );

            Assert.True( reset.IsEnabled );
            await Task.CompletedTask;
        } );
    }
}
