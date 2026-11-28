using Avalonia.Automation;
using Avalonia.Controls;

namespace SharpMarker.Configurator;

internal sealed partial class KeybindingsToolbar
{
    private readonly MenuFlyout _moreMenu = new( );

    private readonly MenuItem _changedStatus = new( ) { IsEnabled = false, Foreground = CompanionTheme.Brushes.TextMuted };

    private readonly MenuItem _copyChanged = new( );

    private Button MoreMenu( )
    {
        var more = new Button { Name = LocalNames.More, Content = "…", Theme = CompanionTheme.Kit.SecondaryButton, Height = ActionHeight, Flyout = _moreMenu };
        AutomationProperties.SetName( more, _text.Keybindings.More );
        ToolTip.SetTip( more, _text.Keybindings.More );
        var path = new MenuItem { Header = _text.Keybindings.CopyConfigPath };
        path.Click += ( _, _ ) => _callbacks.CopyPath( );
        _copyChanged.Header = _text.Keybindings.CopyChangedJson;
        _copyChanged.Click += ( _, _ ) => _callbacks.CopyChanged( );
        _moreMenu.Items.Add( _changedStatus );
        _moreMenu.Items.Add( path );
        _moreMenu.Items.Add( _copyChanged );
        _moreMenu.Items.Add( new Separator( ) );
        _moreMenu.Items.Add( _resetAll );

        return more;
    }
}

file static class LocalNames
{
    internal const string More = "keybindings_more";
}
