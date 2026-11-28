using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

internal sealed partial class KeybindingRow
{
    private readonly WrapPanel _dragHints = new( ) { ItemSpacing = ChipSpacing, LineSpacing = ChipSpacing, IsVisible = false };

    private DrawingConfig? _dragSource;

    internal void ShowDrags( DrawingConfig drawing, Action<string, string>? reveal )
    {
        if ( ReferenceEquals( drawing, _dragSource ) )
        {
            return;
        }

        _dragSource = drawing;
        _dragHints.Children.Clear( );
        if ( DragShortcutBindings.ToolFor( Command.Id ) is not { } tool )
        {
            return;
        }

        var bindings = DragShortcutBindings.ForTool( drawing, tool );
        foreach ( var binding in bindings )
        {
            var label = KeybindingTheme.KeycapText( _text.Drags.Gesture( binding ), splitKeys: false );
            label.Margin = new Thickness( ChipPaddingX, 0 );
            _dragHints.Children.Add( KeybindingTheme.Keycap( label ) );
        }

        var link = new Button
        {
            Name = KeybindingNames.OfSuffix( DragKeybindingNames.EditDrags, Suffix ),
            Content = _text.Drags.EditDrags,
            Theme = CompanionTheme.Kit.GhostButton,
            FontSize = CaptionSize
        };
        AutomationProperties.SetName( link, _text.Drags.EditToolDrags( _label ) );
        var key = DragSetting( drawing, bindings );
        link.Click += ( _, _ ) => reveal?.Invoke( DragSettingNames.Drawing, key );
        _dragHints.Children.Add( link );
        _dragHints.IsVisible = true;
        ShowBelow( );
    }

    private static string DragSetting( DrawingConfig drawing, System.Collections.Immutable.ImmutableArray<DragShortcutBinding> bindings )
    {
        var inherited = bindings.FirstOrDefault( binding => binding.Button == DragSettingNames.Left &&
            drawing.DragTools.Left.Binding( binding.Modifier ).Tool == DragTool.Default );
        if ( inherited is null )
        {
            return DragSettingNames.DragTools;
        }

        return inherited.Modifier switch
        {
            DragModifier.Shift => DragSettingNames.ShiftDragTool,
            DragModifier.Ctrl => DragSettingNames.CtrlDragTool,
            DragModifier.CtrlShift => DragSettingNames.CtrlShiftDragTool,
            DragModifier.Tab => DragSettingNames.TabDragTool,
            _ => DragSettingNames.DragTool
        };
    }
}
