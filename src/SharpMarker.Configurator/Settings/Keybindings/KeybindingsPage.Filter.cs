using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

internal sealed partial class KeybindingsPage
{
    /// <summary>
    /// The model for the document's current bindings and Hyprland reading, rebuilt when either changed since it was made. An edit to another
    /// setting keeps it: the model reads only the bindings, and an applied edit writes only the bindings back.
    /// </summary>
    private KeybindingEditor Model( )
    {
        if ( !IsModelCurrent( ) )
        {
            _model = new KeybindingEditor( _document.Config, HyprlandMap );
        }

        return _model;
    }

    private bool IsModelCurrent( )
    {
        var config = _document.Config;

        return ReferenceEquals( _model.Config.Keybindings, config.Keybindings ) && _model.Config.KeybindingOrder == config.KeybindingOrder &&
               ReferenceEquals( _model.Hyprland, HyprlandMap );
    }

    /// <summary>Brings every row up to date with the document and shows the rows the filter, search and shortcut filter pick.</summary>
    private void Sync( )
    {
        var model = Model( );
        foreach ( var row in _rows )
        {
            if ( model.Find( row.Command.Id ) is { } entry && !row.Shows( entry ) )
            {
                row.Show( entry );
            }
        }

        foreach ( var row in _rows )
        {
            row.ShowDrags( _document.Config.Drawing, _revealSetting );
        }

        ShowHyprlandRows( model );
        _toolbar.SetCounts( model.Count );
        Filter( );
    }

    /// <summary>Shows only the rows that pass the filter, contain every search word, and hold the shortcut being found.</summary>
    private void Filter( )
    {
        WithdrawQuestion( );
        var model = Model( );
        var shown = model
            .Query( _toolbar.Filter, _toolbar.SearchText, _text.Commands, _findChord )
            .Select( entry => entry.Command.Id )
            .ToHashSet( );

        foreach ( var row in _rows )
        {
            row.Container.IsVisible = shown.Contains( row.Command.Id );
            row.ShowKeep( _toolbar.Filter == KeybindingFilter.Conflicts && row.Entry is { HasConflict: true } );
        }

        foreach ( var group in _groups )
        {
            var visible = group.Rows.Children.Any( child => child.IsVisible );
            group.Title.IsVisible = visible;
            group.Card.IsVisible = visible;
            SettingsLayout.Separate( group.Rows );
        }

        _toolbar.ShowCategories( _groups.Where( group => group.Card.IsVisible ).Select( group => group.Category ).ToHashSet( ) );
        _toolbar.SetResets( ShownIds( ).Count, model.Rows.Count( entry => entry.Explicit ) );
        ShowHyprlandFind( model );
        _empty.Text = EmptyText( );
        _empty.IsVisible = shown.Count == 0;
    }

    private List<CommandId> ShownIds( ) =>
    [
        .. _rows
            .Where( row => row.Container.IsVisible && row.Entry is { Explicit: true } )
            .Select( row => row.Command.Id )
    ];

    private string EmptyText( )
    {
        var query = _toolbar.SearchText.Trim( );
        if ( query.Length > 0 )
        {
            return _text.Keybindings.NoSearchMatch( query );
        }

        if ( _findChord is not null )
        {
            return _text.Keybindings.NoChordMatch( MouseButtonNames.ToLabel( _findChord ) );
        }

        return _toolbar.Filter switch
        {
            KeybindingFilter.Modified => _text.Keybindings.NoModified,
            KeybindingFilter.Conflicts => _text.Keybindings.NoConflicts,
            KeybindingFilter.Unbound => _text.Keybindings.NoUnbound,
            KeybindingFilter.TakenByHyprland => _text.Keybindings.NoneTakenByHyprland,
            _ => _text.Keybindings.NoBindings
        };
    }

    internal void ShowModified( )
    {
        _toolbar.ClearFilters( );
        _findChord = null;
        _toolbar.RestoreFilter( KeybindingFilter.Modified );
        Filter( );
    }

    private void GoTo( CommandCategoryId category )
    {
        if ( _groups.FirstOrDefault( group => group.Category == category ) is { } group )
        {
            ScrollTo( group.Title, 8 );
        }
    }

    /// <summary>Scrolls the page so that <paramref name="target"/> sits <paramref name="above"/> pixels below the top of the view.</summary>
    private void ScrollTo( Control target, double above )
    {
        if ( View.FindAncestorOfType<ScrollViewer>( ) is not { Content: Visual content } scroll )
        {
            return;
        }

        var point = target.TranslatePoint( new Avalonia.Point( 0, 0 ), content );
        if ( point is { } top )
        {
            PageScroll.ScrollTo( scroll, new Avalonia.Vector( scroll.Offset.X, Math.Max( 0, top.Y - above ) ) );
        }
    }

}
