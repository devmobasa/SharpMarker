using Avalonia.Controls;
using Avalonia.VisualTree;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

/// <summary>
/// A language switch's shell: the retained shell controls take the new words and a new shell, and the focus goes back where it was. The
/// language switch carries the drafts and the focus across the rebuild.
/// </summary>
public sealed partial class EditorWindow
{
    private readonly QuietUpdate _retexting = new( );

    /// <summary>The drafts and the focus a language switch carries to the pages built in the new words.</summary>
    private readonly LanguageSwitch _languageSwitch;

    private void RestoreLanguageFocus( string? name, bool fromRead )
    {
        if ( fromRead && !IsActive )
        {
            return;
        }

        var revealLanguage = _section == UiLanguageNames.Section && !_search.IsSearching;
        Action fallback = revealLanguage ? ( ) => RevealSetting( UiLanguageNames.Section, UiLanguageNames.Language ) : _search.Focus;

        _languageSwitch.RestoreFocus( name, tryName: !revealLanguage || (fromRead && name is not null), fallback );
    }

    private void DetachShellControls( )
    {
        Control[] retained =
        [
            _sections,
            .. _search.ShellControls,
            _changedSettings,
            _page,
            .. Saving.Bar.ShellControls
        ];
        foreach ( var control in retained )
        {
            if ( control.Parent is Panel panel )
            {
                panel.Children.Remove( control );
            }
        }
    }

    private void RetextShell( )
    {
        DetachShellControls( );

        _sidebarStatuses.Clear( );
        Title = _text.Editor.WindowTitle;
        Saving.Bar.Retext( );

        SettingsTheme.Restyle( this, _text.Controls );
        Content = Shell( AvailableGroups( ) );
    }
}
