using System.Globalization;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Threading;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

public sealed partial class EditorWindow
{
    private readonly UiLanguageEnvironment _languageEnvironment;

    private readonly CultureInfo _formatCulture = CultureInfo.CurrentCulture;

    private readonly CultureInfo _originalUiCulture = CultureInfo.CurrentUICulture;

    /// <summary>After a complete save: applies the language the settings now hold.</summary>
    private void ApplySavedLanguage( ) => ApplyLanguage( _languages.Resolve( _session.Document.Config.Ui.Language, _languageEnvironment ) );

    /// <summary>
    /// After a reload or discard took new text: applies the settings' language when the settings hold no unsaved edit, so a language only
    /// drafted never applies, as when only the style library was discarded. Says whether that rebuilt the window.
    /// </summary>
    private bool ApplySavedLanguage( WaitFocus readFocus )
    {
        if ( _session.Document.Dirty )
        {
            return false;
        }

        return ApplyLanguage( _languages.Resolve( _session.Document.Config.Ui.Language, _languageEnvironment ), replayDrafts: false, readFocus );
    }

    /// <summary>
    /// Rebuilds translated controls after the save batch completes, preserving raw editor drafts and navigation. A Reload or Discard that changes
    /// the language passes <paramref name="replayDrafts"/> false: like its plain rebuild, it shows the documents and keeps only the section,
    /// scroll, focus and keybinding search, so nothing it took back returns. The first load passes false too, as it has no drafts yet. Says
    /// whether it rebuilt the window: only a new language does.
    /// </summary>
    internal bool ApplyLanguage( ConfiguratorText text, bool replayDrafts = true, WaitFocus? readFocus = null )
    {
        if ( _text.Language == text.Language )
        {
            return false;
        }

        var offset = _page.Offset;
        var focus = (_session.Save as SaveSession.Saving)?.Focus ?? _languageSwitch.FocusIdentity( ) ?? readFocus?.NameIfUnfocused;
        var drafts = replayDrafts ? _languageSwitch.Capture( ) : LanguageSwitch.Drafts.None;
        _languageSwitch.CloseFlyouts( );
        _text = text;
        UpdateInterfaceFontNotice( );
        ConfiguratorLanguage.ApplyCulture( text.Language, _formatCulture, _originalUiCulture );
        _retexting.Run( RetextShellAndRebuild );

        _languageSwitch.Replay( drafts );
        UpdateLayout( );
        _page.Offset = offset;
        if ( _focusedOnOpen )
        {
            Dispatcher.UIThread.Post( ( ) => RestoreLanguageFocus( focus, fromRead: readFocus is not null ), DispatcherPriority.Loaded );
            readFocus?.LeaveRestorationToRebuild( );
        }

        return true;
    }

    /// <summary>The shell takes the new words and the pages are built in them, while the section list it refills chooses nothing.</summary>
    private void RetextShellAndRebuild( )
    {
        RetextShell( );
        Rebuild( );
    }

    private sealed record LanguageChoice( string Value, string Caption );

    private FieldParts LanguageField( FieldContext context )
    {
        var combo = new ComboBox
        {
            Width = SettingsTheme.ControlWidth,
            ItemTemplate = new FuncDataTemplate<LanguageChoice>( ( choice, _ ) => new TextBlock { Text = choice?.Caption } )
        };

        // A recognised saved language that is not offered yet stays visible as its value, so choosing an offered one is a change that is written.
        void Show( string? value )
        {
            LanguageChoice[] choices =
            [
                new( UiLanguageNames.Automatic, _text.Interface.Automatic ),
                new( UiLanguageNames.English, _text.Interface.EnglishName )
            ];
            if ( _languages.Contains( UiLanguageNames.SimplifiedChinese ) )
            {
                choices = [.. choices, new( UiLanguageNames.SimplifiedChinese, _text.Interface.SimplifiedChineseName )];
            }

            if ( value is not null && choices.All( choice => choice.Value != value ) )
            {
                choices = [.. choices, new( value, value )];
            }

            // Controls refresh when a field loses focus, which includes opening this list; replacing unchanged items mid-open crashes Avalonia.
            if ( combo.ItemsSource is not LanguageChoice[] shown || !shown.SequenceEqual( choices ) )
            {
                combo.ItemsSource = choices;
            }

            var current = ( LanguageChoice[] ) combo.ItemsSource!;
            var selected = current.FirstOrDefault( choice => choice.Value == value ) ?? current[0];
            if ( !Equals( combo.SelectedItem, selected ) )
            {
                combo.SelectedItem = selected;
            }
        }

        Show( context.Value?.GetValue<string>( ) );
        combo.SelectionChanged += ( _, _ ) =>
        {
            if ( combo.SelectedItem is LanguageChoice choice )
            {
                context.Change( JsonValue.Create( choice.Value ) );
            }
        };

        return new( combo, combo, value => Show( value?.GetValue<string>( ) ) );
    }
}
