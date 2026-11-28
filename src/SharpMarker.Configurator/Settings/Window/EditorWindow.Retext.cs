using Avalonia.Controls;
using Avalonia.LogicalTree;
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

    private void RestoreLanguageFocus( string? name )
    {
        if ( _section == UiLanguageNames.Section && !_search.IsSearching )
        {
            RevealSetting( UiLanguageNames.Section, UiLanguageNames.Language );

            return;
        }

        var control = this.GetLogicalDescendants( ).OfType<Control>( ).FirstOrDefault( control => control.Name == name );
        if ( control is not null )
        {
            if ( SettingFocus.Focus( control ) )
            {
                return;
            }
        }

        _search.Focus( );
    }

    private void DetachShellControls( )
    {
        Control[] retained =
        [
            _sections,
            .. _search.ShellControls,
            _changedSettings,
            _page,
            _noticeRow,
            _bar,
            _closing,
            _conflict,
            _stylesConflict,
            _broken,
            _stylesBroken,
            _noticeText,
            _dot,
            _state,
            _status,
            _copyPath.View,
            _save,
            _discard,
            _reload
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
        _save.Content = _text.Editor.Save;
        _discard.Content = _text.Editor.Discard;
        _reload.Content = _text.Editor.Reload;
        _broken.Content = _text.Editor.ReplaceBroken;
        _stylesBroken.Content = _text.Editor.ReplaceBroken;
        RetextChoices( _conflict );
        RetextChoices( _stylesConflict );
        foreach ( var button in _closing.Children.OfType<Button>( ) )
        {
            button.Content = button.Name switch
            {
                EditorNames.ContinueEditing => _text.Editor.ContinueEditing,
                EditorNames.DiscardAndClose => _text.Editor.DiscardAndClose,
                EditorNames.SaveAndClose => _text.Editor.SaveAndClose,
                _ => button.Content
            };
        }

        SettingsTheme.Restyle( this, _text.Controls );
        Content = Shell( AvailableGroups( ) );
    }

    private void RetextChoices( WrapPanel panel )
    {
        foreach ( var button in panel.Children.OfType<Button>( ) )
        {
            var discard = button.Name?.EndsWith( EditorNames.DiscardSuffix, StringComparison.Ordinal ) == true;
            button.Content = discard ? _text.Editor.DiscardAndReload : _text.Editor.Overwrite;
        }
    }
}
