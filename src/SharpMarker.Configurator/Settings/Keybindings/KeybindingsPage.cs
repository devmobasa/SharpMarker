using System.Collections.Immutable;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;
using SharpMarker.Services.Shortcuts;

namespace SharpMarker.Configurator;

/// <summary>
/// The Keybindings page: every bindable command in a row grouped by category, with a toolbar for search, filters and the reset
/// actions. A row shows its chords as keycap chips that are recorded, replaced, added and removed in place; a chord that belongs
/// to another command opens a panel under the row instead of creating a conflict. All the decisions live in
/// <see cref="KeybindingEditor"/>; this class draws its results and applies them to the document.
/// </summary>
internal sealed partial class KeybindingsPage : ISettingsPage
{
    private const double RevealContext = 96;

    private readonly ConfiguratorText _text;

    private readonly ConfigurationDocument _document;

    private readonly Func<string> _launcher;

    private readonly Action _changed;

    private readonly Action _removed;

    /// <summary>Whether the page still shows what the document holds; a page a rebuild or a load has retired writes nothing.</summary>
    private readonly Func<bool> _current;

    private readonly List<KeybindingRow> _rows = [];

    private readonly List<CategoryGroup> _groups = [];

    private readonly KeybindingsToolbar _toolbar;

    private readonly TextBlock _empty = new( );

    private KeybindingEditor _model;

    private string? _findChord;

    /// <param name="document">The edited configuration.</param>
    /// <param name="search">The search text to start with, so a rebuilt page keeps its filter.</param>
    /// <param name="changed">Runs after an edit to a binding.</param>
    /// <param name="removed">Runs after an unsupported binding is removed, to rebuild the window.</param>
    /// <param name="hyprland">Hyprland's binds; null shows nothing about Hyprland.</param>
    /// <param name="current">Whether the page still belongs to the window's current build and the document's current content.</param>
    /// <param name="windowsPreview">Whether the preview owns separate Windows global shortcuts.</param>
    internal KeybindingsPage( ConfigurationDocument document, string search, Action changed, Action removed, ConfiguratorText text,
        HyprlandKeySource? hyprland = null, Action<string, string>? revealSetting = null, Func<string>? launcher = null,
        Func<bool>? current = null, bool windowsPreview = false )
    {
        _current = current ?? (( ) => true);
        _text = text;
        _revealSetting = revealSetting;
        _document = document;
        _launcher = launcher ?? HyprlandBindText.InstalledLauncher;
        _changed = changed;
        _removed = removed;
        _hyprland = hyprland;
        _model = new KeybindingEditor( document.Config, HyprlandMap );
        var categories = _model
            .Rows.Select( entry => entry.Command.CategoryId )
            .Distinct( )
            .ToArray( );

        _toolbar = new KeybindingsToolbar( search, categories, Callbacks( ), text );
        View = SettingsLayout.Page( text.Keybindings.Title, SettingsCatalog.SectionDescription( KeybindingNames.Section, text ) );
        if ( windowsPreview )
        {
            View.Children.Add( SettingsLayout.Note( text.Editor.WindowsShortcutScope ) );
        }

        View.Children.Add( _toolbar.View );
        AddNotesAndShapeSuggestions( );
        if ( Unsupported( ) is { } unsupported )
        {
            View.Children.Add( SettingsLayout.CardTitle( text.Keybindings.UnsupportedTitle ) );
            View.Children.Add( unsupported );
        }

        AddHyprland( );
        AddGroups( categories );
        _empty.Name = KeybindingNames.SearchEmpty;
        _empty.Foreground = CompanionTheme.Brushes.TextMuted;
        _empty.TextWrapping = TextWrapping.Wrap;
        _empty.Margin = new Thickness( 2, CompanionTheme.Unit, 0, 0 );
        View.Children.Add( _empty );
        View.DetachedFromVisualTree += ( _, _ ) => Detached( );
        Sync( );
    }

    internal StackPanel View { get; }

    Control ISettingsPage.View => View;

    /// <summary>Reveals the row of the command with this id.</summary>
    bool ISettingsPage.Reveal( string key )
    {
        Reveal( new CommandId( key ) );

        return true;
    }

    void ISettingsPage.Refresh( SettingsSession session ) => ShowIssues( session.Snapshot.Diagnostics );

    object? ISettingsPage.CaptureDrafts( ) => CaptureViewState( );

    void ISettingsPage.RestoreDrafts( object drafts ) => RestoreViewState( ( ViewState ) drafts );

    internal string SearchText => _toolbar.SearchText;

    /// <summary>The command whose row is spotlit after <see cref="Reveal"/>, or null once the spotlight has ended.</summary>
    internal CommandId? Highlighted => _rows.FirstOrDefault( row => RowSpotlight.IsShown( row.Container ) )?.Command.Id;

    /// <summary>Shows each issue on the rows of the commands it concerns: errors as Invalid, collisions as Conflict on both commands.</summary>
    internal void ShowIssues( ImmutableArray<BindingIssue> issues )
    {
        foreach ( var row in _rows )
        {
            var id = row.Command.Id;
            var errors = issues
                .Where( issue => issue.Kind == BindingIssueKind.UnsupportedBinding && issue.Command == id )
                .ToArray( );

            var conflicts = issues
                .Where( issue => issue.Kind == BindingIssueKind.Collision && (issue.Command == id || issue.Winner == id) )
                .ToArray( );

            var message = string.Join( '\n', errors
                .Concat( conflicts )
                .Select( issue => _text.Keybindings.Issue( issue, _text.Commands ) ) );

            row.ShowIssue( message, errors.Length > 0, conflicts.Length > 0 );
        }
    }

    /// <summary>
    /// Shows a command's row for global search: clears the search, the filter and the shortcut filter, scrolls the row into view,
    /// focuses it and spotlights it for a moment.
    /// </summary>
    internal void Reveal( CommandId id )
    {
        Enter( Ended );
        _findChord = null;
        _toolbar.ClearFilters( );
        Filter( );
        if ( _rows.FirstOrDefault( row => row.Command.Id == id ) is not { } row )
        {
            RevealUnsupported( id );

            return;
        }

        RowSpotlight.Show( row.Container );
        Dispatcher.UIThread.Post( ( ) => Focus( row ), DispatcherPriority.Loaded );
    }

    private void Focus( KeybindingRow row )
    {
        ScrollTo( row.Container, RevealContext );
        row.FocusChip( 0 );
    }

    private ToolbarCallbacks Callbacks( ) => new( Filter, StartFind, ClearFind, GoTo, AskReset, ConfirmReset, WithdrawQuestion, CopyConfigPath, CopyChanged );

    private void AddGroups( IEnumerable<CommandCategoryId> categories )
    {
        foreach ( var category in categories )
        {
            var rows = new StackPanel( );
            foreach ( var entry in _model.Rows.Where( entry => entry.Command.CategoryId == category ) )
            {
                var row = NewRow( entry );
                rows.Children.Add( row.Container );
            }

            var id = _model.Rows.First( entry => entry.Command.CategoryId == category ).Command.Id;
            var title = SettingsLayout.CardTitle( _text.Commands.Entries[id].Category );
            var card = SettingsLayout.Card( rows );
            _groups.Add( new CategoryGroup( category, title, card, rows ) );
            View.Children.Add( title );
            View.Children.Add( card );
        }
    }

    private KeybindingRow NewRow( KeybindingEntry entry )
    {
        var row = new KeybindingRow( entry.Command, _text )
        {
            ResolveLauncher = _launcher,
            Record = StartRecording,
            RemoveRequested = RemoveChip,
            ResetRequested = ResetRow,
            EditRequested = StartText,
            KeepRequested = KeepRow
        };

        row.Show( entry );
        row.ShowDrags( _document.Config.Drawing, _revealSetting );
        _rows.Add( row );

        return row;
    }

    private sealed record CategoryGroup( CommandCategoryId Category, Control Title, Border Card, StackPanel Rows );
}
