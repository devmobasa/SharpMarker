using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Configurator;

internal sealed partial class SavedSessionsCard
{
    /// <summary>Builds the list again from the last result; typed names and destinations start again from their defaults.</summary>
    private void Fill( )
    {
        _list.Children.Clear( );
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
        rows.Children.Add( Field( index, SavedSessionsNames.DisplayName, entry.DisplayName, _text.DisplayName, SavedSessionsNames.SaveName, _text.SaveName,
            name => RunAsync( ( library, _ ) => library.Rename( entry.Path, name ), _ => _text.Renamed( name.Trim( ) ) ) ) );

        rows.Children.Add( Field( index, SavedSessionsNames.DuplicateTarget, SessionLibrary.SiblingTarget( entry.Path, LocalNames.CopyWord ),
            _text.DuplicateTarget, SavedSessionsNames.Duplicate, _text.Duplicate,
            target => DuplicateAsync( entry, target ) ) );

        rows.Children.Add( Field( index, SavedSessionsNames.MoveTarget, SessionLibrary.SiblingTarget( entry.Path, LocalNames.MoveWord ),
            _text.MoveTarget, SavedSessionsNames.Move, _text.Move,
            target => MoveAsync( entry, target ) ) );

        rows.Children.Add( _armed?.Path == entry.Path ? Confirmation( entry, index ) : Actions( entry, index ) );

        return new Border
        {
            BorderBrush = CompanionTheme.Brushes.BorderMuted,
            BorderThickness = new Thickness( 0, index == 0 ? 0 : 1, 0, 0 ),
            Padding = new Thickness( 0, index == 0 ? 0 : 1.5 * CompanionTheme.Unit, 0, 0 ),
            Child = rows
        };
    }

    private Task DuplicateAsync( CatalogueEntry entry, string target ) =>
        RunAsync( ( library, policy ) => library.Duplicate( entry.Path, target, policy ), result => _text.Duplicated( entry.DisplayName, result.Path! ) );

    private Task MoveAsync( CatalogueEntry entry, string target ) =>
        RunAsync( ( library, policy ) => library.Move( entry.Path, target, policy ), result => _text.Moved( entry.DisplayName, result.Path! ) );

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

    private Grid Field( int index, string boxPart, string value, string placeholder, string buttonPart, string label, Func<string, Task> run )
    {
        var box = new TextBox { Name = SavedSessionsNames.Of( index, boxPart ), Text = value, PlaceholderText = placeholder };
        AutomationProperties.SetName( box, placeholder );
        var button = ActionButton( SavedSessionsNames.Of( index, buttonPart ), label, ( ) => run( box.Text ?? "" ) );
        button.Margin = new Thickness( CompanionTheme.Unit, 0, 0, 0 );
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions( LocalNames.FieldColumns ) };
        grid.Children.Add( box );
        Grid.SetColumn( button, 1 );
        grid.Children.Add( button );

        return grid;
    }

    private WrapPanel Actions( CatalogueEntry entry, int index ) => new( )
    {
        ItemSpacing = CompanionTheme.Unit,
        LineSpacing = CompanionTheme.Unit,
        Children =
        {
            ActionButton( SavedSessionsNames.Of( index, SavedSessionsNames.Reveal ), _text.Reveal, ( ) => RevealAsync( entry ) ),
            ActionButton( SavedSessionsNames.Of( index, SavedSessionsNames.ClearTools ), _text.ClearTools, ( ) => ArmAsync( entry.Path, tools: true ) ),
            ActionButton( SavedSessionsNames.Of( index, SavedSessionsNames.Clear ), _text.Clear, ( ) => ArmAsync( entry.Path ) ),
            ActionButton( SavedSessionsNames.Of( index, SavedSessionsNames.Forget ), _text.Forget,
                ( ) => RunAsync( ( library, _ ) => library.Forget( entry.Path ), _ => _text.Forgot( entry.DisplayName ) ) )
        }
    };

    /// <summary>The armed clear: what it does, Confirm clear and Cancel; nothing changes until Confirm clear.</summary>
    private StackPanel Confirmation( CatalogueEntry entry, int index )
    {
        var confirm = ActionButton( SavedSessionsNames.Of( index, SavedSessionsNames.ConfirmClear ), _text.ConfirmClear,
            ( ) => ClearAsync( entry ) );

        confirm.Theme = CompanionTheme.Kit.PrimaryButton;
        var choices = new WrapPanel
        {
            ItemSpacing = CompanionTheme.Unit,
            LineSpacing = CompanionTheme.Unit,
            Children = { confirm, ActionButton( SavedSessionsNames.Of( index, SavedSessionsNames.CancelClear ), _text.Cancel, ( ) => ArmAsync( null ) ) }
        };

        var prompt = _armed is { Tools: true } ? _text.ConfirmToolsPrompt( entry.DisplayName ) : _text.ConfirmPrompt( entry.DisplayName );

        return new StackPanel { Spacing = CompanionTheme.Unit, Children = { new TextBlock { Text = prompt, TextWrapping = TextWrapping.Wrap }, choices } };
    }

    private Task ClearAsync( CatalogueEntry entry )
    {
        if ( _armed is not { Tools: true } )
        {
            return RunAsync( ( library, policy ) => library.Clear( entry.Path, policy ), result => Cleared( entry, result ) );
        }

        var config = _config( );

        return RunAsync( ( library, _ ) => library.ClearToolState( entry.Path, config ),
            result => result.NothingSaved ? _text.NothingSaved( entry.DisplayName ) : _text.ClearedTools( entry.DisplayName ) );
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
