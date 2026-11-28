using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed partial class SimplifiedChineseEditorTests
{
    [AvaloniaFact]
    public async Task BindingConflictAndTextEditorKeepEnglishCommandNamesAndChordTokens( )
    {
        await SettingsWindowTests.WithText( Text( ), ( window, _, _ ) =>
        {
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, KeybindingNames.Of( KeybindingNames.Chip, CommandIds.ToolPen, 0 ) ) );
            window.KeyPress( Key.K, RawInputModifiers.Control, PhysicalKey.K, null );
            window.KeyRelease( Key.K, RawInputModifiers.None, PhysicalKey.K, null );
            window.UpdateLayout( );
            var labels = SelectedTextAssertions.Labels( window ).ToArray( );
            Assert.Contains( labels, IsChordConflict );
            Assert.Equal( "替换", FindBinding<Button>( window, KeybindingNames.ConflictReplace ).Content );
            ClickBinding( window, KeybindingNames.ConflictCancel );
            ClickBinding( window, KeybindingNames.EditText );
            var editor = FindBinding<TextBox>( window, KeybindingNames.TextEditor );
            Assert.Equal( "以文本输入快捷键，用逗号或换行分隔", AutomationProperties.GetName( editor ) );
            Assert.Equal( "Ctrl+K, Alt+Escape", editor.PlaceholderText );
            SettingsWindowTests.Type( editor, "Ctrl+Nonsense" );
            Assert.Equal( "Ctrl+Nonsense：不支持按键“Nonsense”。", FindBinding<TextBlock>( window, KeybindingNames.TextError ).Text );
            Assert.False( FindBinding<Button>( window, KeybindingNames.TextApply ).IsEnabled );
            SettingsWindowTests.Type( editor, "Ctrl+K, Ctrl+W" );
            ClickBinding( window, KeybindingNames.TextApply );
            Assert.Equal( "Ctrl+K, Ctrl+W", editor.Text );
            Assert.Equal( "取消", FindBinding<Button>( window, KeybindingNames.ConflictCancel ).Content );
            ClickBinding( window, KeybindingNames.ConflictCancel );

            return Task.CompletedTask;
        }, section: ConfiguratorSections.Keybindings );
    }

    [AvaloniaFact]
    public async Task ToolbarLayoutNamesAndAccessibilityUseChineseWithStableIds( )
    {
        await SettingsWindowTests.WithText( Text( ), ( window, _, _ ) =>
        {
            var id = ToolbarNames.Cell( ToolbarNames.LayoutRow( "presets" ), ToolbarLayout.Simple );
            var cell = AboutWindowTests.Find<CheckBox>( window, id );
            // Layout choice captions belong to another area and remain English in this isolated composition.
            Assert.Equal( "Simple 布局中的 显示预设", AutomationProperties.GetName( cell ) );
            Assert.Equal( id, cell.Name );
            Assert.Contains( "各布局中的显示项目", SelectedTextAssertions.Labels( window ) );

            return Task.CompletedTask;
        }, section: SettingsCatalogNames.Toolbar );
    }

    private static T FindBinding<T>( Window window, string prefix ) where T : Control =>
        AboutWindowTests.Find<T>( window, KeybindingNames.Of( prefix, CommandIds.ToolPen ) );

    private static void ClickBinding( Window window, string prefix ) => AboutWindowTests.Click( FindBinding<Button>( window, prefix ) );

    private static bool IsChordConflict( string value ) =>
        value.StartsWith( "Ctrl+K 已由 ", StringComparison.Ordinal ) && value.EndsWith( " 使用。", StringComparison.Ordinal );
}
