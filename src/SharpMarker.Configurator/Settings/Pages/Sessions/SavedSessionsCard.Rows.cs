using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Configurator;

internal sealed partial class SavedSessionsCard
{
    /// <summary>Builds the list again from the last result, keeping typed names and destinations and the focused button.</summary>
    private void Fill( )
    {
        KeepTyped( );
        _list.Children.Clear( );
        AddRows( );
        RestoreFocus( );
    }

    private void AddRows( )
    {
        if ( !_loaded )
        {
            return;
        }

        if ( _items.IsEmpty && _unconfirmedPublication is null )
        {
            var empty = SettingsLayout.Note( _text.Empty );
            empty.Name = SavedSessionsNames.Empty;
            _list.Children.Add( empty );

            return;
        }

        for ( var index = 0; index < _items.Length; index++ )
        {
            _list.Children.Add( Row( _items[index], index ) );
        }

        if ( _unconfirmedPublication is { } publication )
        {
            // It is not a catalogue entry yet, so show its files without offering catalogue actions.
            _list.Children.Add( Details( publication, _items.Length ) );
        }
    }

    private Border Row( SavedSessionItem item, int index )
    {
        var entry = item.Entry;
        var rows = new StackPanel { Spacing = CompanionTheme.Unit };
        rows.Children.Add( Details( item, index ) );
        var name = new RowField( SavedSessionsNames.DisplayName, entry.DisplayName, _text.DisplayName, SavedSessionsNames.SaveName, _text.SaveName );
        rows.Children.Add( Field( entry, index, name, typed => RenameAsync( entry, typed ) ) );

        var copy = new RowField( SavedSessionsNames.DuplicateTarget, SessionLibrary.SiblingTarget( entry.Path, LocalNames.CopyWord ),
            _text.DuplicateTarget, SavedSessionsNames.Duplicate, _text.Duplicate, IsPath: true );
        rows.Children.Add( Field( entry, index, copy, target => DuplicateAsync( entry, target ) ) );

        var move = new RowField( SavedSessionsNames.MoveTarget, SessionLibrary.SiblingTarget( entry.Path, LocalNames.MoveWord ),
            _text.MoveTarget, SavedSessionsNames.Move, _text.Move, IsPath: true );
        rows.Children.Add( Field( entry, index, move, target => MoveAsync( entry, target ) ) );

        rows.Children.Add( _armed?.Path == entry.Path ? Confirmation( entry, index ) : Actions( entry, index ) );

        return new Border
        {
            BorderBrush = CompanionTheme.Brushes.BorderMuted,
            BorderThickness = new Thickness( 0, index == 0 ? 0 : 1, 0, 0 ),
            Padding = new Thickness( 0, index == 0 ? 0 : 1.5 * CompanionTheme.Unit, 0, 0 ),
            Child = rows
        };
    }

    private Task RenameAsync( CatalogueEntry entry, string name ) =>
        RunAsync( ( library, _ ) => library.Rename( entry.Path, name ), _ => _text.Renamed( name.Trim( ) ), entry.Path );

    private Task DuplicateAsync( CatalogueEntry entry, string target ) =>
        RunAsync( ( library, policy ) => library.Duplicate( entry.Path, target, policy ), result => _text.Duplicated( entry.DisplayName, result.Path! ),
            entry.Path );

    private Task MoveAsync( CatalogueEntry entry, string target ) =>
        RunAsync( ( library, policy ) => library.Move( entry.Path, target, policy ), result => _text.Moved( entry.DisplayName, result.Path! ), entry.Path );

    private Task ForgetAsync( CatalogueEntry entry ) =>
        RunAsync( ( library, _ ) => library.Forget( entry.Path ), _ => _text.Forgot( entry.DisplayName ), entry.Path );

    /// <summary>The display name, then the file, the catalogue's times and the files beside it, as Wayscriber's session card lists them.</summary>
    private StackPanel Details( SavedSessionItem item, int index )
    {
        var entry = item.Entry;
        var details = new StackPanel { Spacing = 2, Name = SavedSessionsNames.Of( index, SavedSessionsNames.Details ) };
        details.Children.Add( new TextBlock
        {
            Text = entry.DisplayName,
            FontWeight = CompanionTheme.Type.BodyStrong.Weight,
            TextTrimming = TextTrimming.CharacterEllipsis
        } );
        details.Children.Add( Muted( entry.Path ) );
        details.Children.Add( Muted( _text.Times( Time( entry.CreatedUtc ), Time( entry.LastOpenedUtc ), Time( entry.LastSavedUtc ) ) ) );
        details.Children.Add( Muted( _text.Artifacts( item.Artifacts ) ) );

        return details;
    }

    private Grid Field( CatalogueEntry entry, int index, RowField field, Func<string, Task> run )
    {
        var part = new RowPart( entry.Path, field.Part );
        var text = _typed.GetValueOrDefault( part, field.Initial );
        var (view, box) = Box( entry, SavedSessionsNames.Of( index, field.Part ), field, text );
        _boxes.Add( part, (box, field.Initial) );

        var button = RowButton( entry, index, field.ActionPart, field.Action, ( ) => run( box.Text ?? "" ) );
        button.Margin = new Thickness( CompanionTheme.Unit, 0, 0, 0 );

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions( LocalNames.FieldColumns ) };
        grid.Children.Add( view );
        Grid.SetColumn( button, 1 );
        grid.Children.Add( button );

        return grid;
    }

    /// <summary>A name's text box, or a destination's with Browse beside it, as wide as the row allows.</summary>
    private (Control View, TextBox Box) Box( CatalogueEntry entry, string name, RowField field, string text )
    {
        var label = _controls.Named( field.Label, entry.DisplayName );
        if ( field.IsPath )
        {
            var path = new PathField( _controls, name, field.Label, _picker, optional: false, field.Label, _ => { },
                System.IO.Path.GetFileName( field.Initial ) )
            { Width = double.NaN };

            path.Show( text );
            AutomationProperties.SetName( path.Box, label );
            AutomationProperties.SetName( path.Browse, _controls.Named( _controls.BrowseFor( field.Label ), entry.DisplayName ) );

            return (path, path.Box);
        }

        var box = new TextBox { Name = name, Text = text, PlaceholderText = field.Label };
        AutomationProperties.SetName( box, label );

        return (box, box);
    }

    private Button RowButton( CatalogueEntry entry, int index, string part, string label, Func<Task> action )
    {
        var button = ActionButton( SavedSessionsNames.Of( index, part ), label, action );
        AutomationProperties.SetName( button, _controls.Named( label, entry.DisplayName ) );
        _buttons.Add( new RowPart( entry.Path, part ), button );

        return button;
    }

    private WrapPanel Actions( CatalogueEntry entry, int index ) => new( )
    {
        ItemSpacing = CompanionTheme.Unit,
        LineSpacing = CompanionTheme.Unit,
        Children =
        {
            RowButton( entry, index, SavedSessionsNames.Reveal, _text.Reveal, ( ) => RevealAsync( entry ) ),
            RowButton( entry, index, SavedSessionsNames.ClearTools, _text.ClearTools, ( ) => ArmAsync( entry.Path, tools: true ) ),
            RowButton( entry, index, SavedSessionsNames.Clear, _text.Clear, ( ) => ArmAsync( entry.Path ) ),
            RowButton( entry, index, SavedSessionsNames.Forget, _text.Forget, ( ) => ForgetAsync( entry ) )
        }
    };

    /// <summary>The armed clear: what it does, Confirm clear and Cancel; nothing changes until Confirm clear.</summary>
    private StackPanel Confirmation( CatalogueEntry entry, int index )
    {
        var confirm = RowButton( entry, index, SavedSessionsNames.ConfirmClear, _text.ConfirmClear, ( ) => ClearAsync( entry ) );
        confirm.Theme = CompanionTheme.Kit.PrimaryButton;
        var choices = new WrapPanel
        {
            ItemSpacing = CompanionTheme.Unit,
            LineSpacing = CompanionTheme.Unit,
            Children = { confirm, RowButton( entry, index, SavedSessionsNames.CancelClear, _text.Cancel, ( ) => ArmAsync( null ) ) }
        };

        var prompt = _armed is { Tools: true } ? _text.ConfirmToolsPrompt( entry.DisplayName ) : _text.ConfirmPrompt( entry.DisplayName );

        return new StackPanel { Spacing = CompanionTheme.Unit, Children = { new TextBlock { Text = prompt, TextWrapping = TextWrapping.Wrap }, choices } };
    }

    private Task ClearAsync( CatalogueEntry entry )
    {
        if ( _armed is not { Tools: true } )
        {
            return RunAsync( ( library, policy ) => library.Clear( entry.Path, policy ), result => Cleared( entry, result ), entry.Path );
        }

        var config = _config( );

        return RunAsync( ( library, _ ) => library.ClearToolState( entry.Path, config ),
            result => result.NothingSaved ? _text.NothingSaved( entry.DisplayName ) : _text.ClearedTools( entry.DisplayName ), entry.Path );
    }

    private string Cleared( CatalogueEntry entry, SessionLibraryResult result )
    {
        if ( result.NothingSaved )
        {
            return _text.NothingSaved( entry.DisplayName );
        }

        return _text.Cleared( entry.DisplayName, result.Path ?? "" );
    }

    private string Time( DateTimeOffset? time )
    {
        if ( time is not { } value )
        {
            return _text.Never;
        }

        return value
            .ToLocalTime( )
            .ToString( LocalNames.TimeFormat, CultureInfo.InvariantCulture );
    }

    private static TextBlock Muted( string text ) => new( )
    {
        Text = text,
        FontSize = CompanionTheme.Type.Description.Size,
        Foreground = CompanionTheme.Brushes.TextMuted,
        TextWrapping = TextWrapping.Wrap
    };
}

file static class LocalNames
{
    /// <summary>Wayscriber's default duplicate destination: the name followed by this word, beside the original.</summary>
    internal const string CopyWord = "copy";

    /// <summary>Wayscriber's default move destination: the name followed by this word, beside the original.</summary>
    internal const string MoveWord = "moved";

    internal const string FieldColumns = "*,Auto";

    /// <summary>Wayscriber's catalogue time format.</summary>
    internal const string TimeFormat = "yyyy-MM-dd HH:mm";
}
