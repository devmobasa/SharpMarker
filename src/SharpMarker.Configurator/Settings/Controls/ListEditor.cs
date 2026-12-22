using System.Collections.Immutable;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Path = Avalonia.Controls.Shapes.Path;

namespace SharpMarker.Configurator;

/// <summary>
/// An ordered list of text items, one row each with Up, Down and Remove, and a line saying so when it is empty. Adding is left to the
/// owner, which calls <see cref="Add"/> from whatever control picks the item. Every change is reported as the new list. A row can carry
/// a note, such as a font that is not installed.
/// </summary>
internal sealed class ListEditor : StackPanel
{
    internal const string ItemInfix = "_item_";

    internal const string UpInfix = "_up_";

    internal const string DownInfix = "_down_";

    internal const string RemoveInfix = "_remove_";

    internal const string EmptySuffix = "_empty";

    private const double ButtonSize = 28;

    private const double GlyphSize = 12;

    private static readonly Geometry UpGeometry = Geometry.Parse( "M 2 8 L 6 4 L 10 8" );

    private static readonly Geometry DownGeometry = Geometry.Parse( "M 2 4 L 6 8 L 10 4" );

    private static readonly Geometry RemoveGeometry = Geometry.Parse( "M 3 3 L 9 9 M 9 3 L 3 9" );

    private readonly bool _removable;

    private readonly ControlsText _text;

    private readonly string _name;

    private readonly Func<string, string> _display;

    private readonly Action<ImmutableArray<string>> _changed;

    private readonly TextBlock _empty;

    private readonly StackPanel _rows = new( );

    private ImmutableArray<string> _items = [];

    private IReadOnlyDictionary<int, string> _notes = ImmutableDictionary<int, string>.Empty;

    /// <param name="name">Names the list; its rows and buttons are named after it.</param>
    /// <param name="emptyText">What the list says when it has no items.</param>
    /// <param name="display">The text of an item, such as a command's label for its id.</param>
    /// <param name="changed">Receives the new list after each move, removal or addition.</param>
    /// <param name="removable">Whether rows have a Remove button; a list that only reorders a fixed set has none.</param>
    internal ListEditor( ControlsText text, string name, string emptyText, Func<string, string> display, Action<ImmutableArray<string>> changed,
        bool removable = true )
    {
        _text = text;
        _removable = removable;
        _name = name;
        _display = display;
        _changed = changed;
        Name = name;
        _empty = new TextBlock { Name = name + EmptySuffix, Text = emptyText, Foreground = CompanionTheme.Brushes.TextFaint, TextWrapping = TextWrapping.Wrap };
        Children.Add( _empty );
        Children.Add( _rows );
        Show( [] );
    }

    internal ImmutableArray<string> Items => _items;

    /// <summary>The control that picks an item to add, which takes the focus when the last item is removed.</summary>
    internal Control? Adder { get; init; }

    internal bool IsEmpty => _items.IsEmpty;

    /// <summary>Shows a list the setting holds, without reporting it as an edit; the rows stay as they are when nothing differs.</summary>
    internal void Show( ImmutableArray<string> items )
    {
        if ( _items.SequenceEqual( items ) && _rows.Children.Count == items.Length )
        {
            return;
        }

        _items = items;
        Rebuild( );
    }

    /// <summary>Adds an item at the end; an item the list already holds, ignoring case, is left where it is.</summary>
    internal bool Add( string item )
    {
        var text = item.Trim( );
        if ( text.Length == 0 || _items.Contains( text, StringComparer.OrdinalIgnoreCase ) )
        {
            return false;
        }

        Commit( _items.Add( text ) );

        return true;
    }

    /// <summary>Puts a note under the rows it names, by index, such as that a font is not installed.</summary>
    internal void ShowNotes( IReadOnlyDictionary<int, string> notes )
    {
        _notes = notes;
        Rebuild( );
    }

    /// <summary>The name of one part of a list's row: the infix says which, such as the item or a move button, and the index which row.</summary>
    internal static string PartName( string list, string infix, int index ) => list + infix + index;

    internal Button? Find( string infix, int index ) => _rows
        .Children.OfType<Grid>( )
        .ElementAtOrDefault( index )
        ?.Children.OfType<Button>( )
        .FirstOrDefault( button => button.Name == PartName( _name, infix, index ) );

    private void Commit( ImmutableArray<string> items )
    {
        _items = items;
        Rebuild( );
        _changed( items );
    }

    private void Rebuild( )
    {
        _rows.Children.Clear( );
        for ( var index = 0; index < _items.Length; index++ )
        {
            _rows.Children.Add( Row( index ) );
        }

        _empty.IsVisible = _items.IsEmpty;
        _rows.IsVisible = !_items.IsEmpty;
    }

    private Grid Row( int index )
    {
        var item = _items[index];
        var text = _display( item );
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions( "*,Auto,Auto,Auto" ), Margin = new Thickness( 0, 2 ) };
        row.Children.Add( Label( index, text ) );
        row.Children.Add( Move( UpInfix, index, text, UpGeometry, -1 ) );
        row.Children.Add( Move( DownInfix, index, text, DownGeometry, 1 ) );
        if ( _removable )
        {
            row.Children.Add( Remove( index, text ) );
        }

        return row;
    }

    private StackPanel Label( int index, string text )
    {
        var label = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness( 0, 0, CompanionTheme.Unit, 0 ) };
        label.Children.Add( new TextBlock { Name = PartName( _name, ItemInfix, index ), Text = text, TextTrimming = TextTrimming.CharacterEllipsis } );
        if ( _notes.TryGetValue( index, out var note ) )
        {
            label.Children.Add( new TextBlock
            {
                Text = note,
                FontSize = CompanionTheme.Type.Description.Size,
                Foreground = CompanionTheme.Brushes.Warning.Foreground,
                TextWrapping = TextWrapping.Wrap
            } );
        }

        return label;
    }

    private Button Move( string infix, int index, string text, Geometry glyph, int step )
    {
        var target = index + step;
        var button = IconButton( infix, index, glyph );
        button.IsEnabled = target >= 0 && target < _items.Length;
        Grid.SetColumn( button, step < 0 ? 1 : 2 );
        AutomationProperties.SetName( button, _text.MoveItem( text, step < 0 ) );
        ToolTip.SetTip( button, step < 0 ? _text.MoveUp : _text.MoveDown );
        button.Click += ( _, _ ) => MoveItem( index, target, infix );

        return button;
    }

    private Button Remove( int index, string text )
    {
        var button = IconButton( RemoveInfix, index, RemoveGeometry );
        Grid.SetColumn( button, 3 );
        AutomationProperties.SetName( button, _text.RemoveItem( text ) );
        ToolTip.SetTip( button, _text.Remove );
        button.Click += ( _, _ ) => RemoveItem( index );

        return button;
    }

    private Button IconButton( string infix, int index, Geometry glyph )
    {
        var button = new Button
        {
            Name = PartName( _name, infix, index ),
            Theme = CompanionTheme.Kit.GhostButton,
            Width = ButtonSize,
            Height = ButtonSize,
            VerticalAlignment = VerticalAlignment.Center
        };

        var icon = new Path
        {
            Data = glyph,
            Width = GlyphSize,
            Height = GlyphSize,
            Stretch = Stretch.Uniform,
            StrokeThickness = 1.5,
            StrokeLineCap = PenLineCap.Round,
            StrokeJoin = PenLineJoin.Round,
            IsHitTestVisible = false
        };

        icon.Bind( Shape.StrokeProperty, button.GetObservable( Avalonia.Controls.Primitives.TemplatedControl.ForegroundProperty ) );
        button.Content = icon;

        return button;
    }

    /// <summary>Swaps an item with its neighbour, keeping the focus on the same kind of button where the item now is.</summary>
    private void MoveItem( int from, int to, string infix )
    {
        var items = _items.ToBuilder( );
        (items[from], items[to]) = (items[to], items[from]);
        Commit( items.ToImmutable( ) );
        var button = Find( infix, to );
        if ( button is { IsEnabled: true } )
        {
            button.Focus( );
        }
        else
        {
            Find( infix == UpInfix ? DownInfix : UpInfix, to )
                ?.Focus( );
        }
    }

    /// <summary>Removes an item and puts the focus on the next item's Remove button, else the previous one's, else on the adder.</summary>
    private void RemoveItem( int index )
    {
        Commit( _items.RemoveAt( index ) );
        if ( _items.IsEmpty )
        {
            Adder?.Focus( );

            return;
        }

        Find( RemoveInfix, Math.Min( index, _items.Length - 1 ) )
            ?.Focus( );
    }
}
