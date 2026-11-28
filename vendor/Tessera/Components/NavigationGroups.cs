using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Tessera;

/// <summary>
/// Collapsible groups in a navigation list whose headings and items are <see cref="ListBoxItem"/>s in the list's own items. A heading
/// made collapsible opens and closes the items after it, up to the next collapsible heading, with a left mouse press, pen tip or touch.
/// Headings never take pointer selection. A collapsed group keeps only its selected item visible, preserving the list's Tab stop
/// without changing selection; it hides when selection moves elsewhere. The heading stays collapsed. <see cref="Reveal"/> opens the
/// group of an item chosen elsewhere, and Up, Down, Home and End, including Shift and Control combinations,
/// open a collapsed group before the list moves into it, so the keyboard still reaches every item. NavigationGroups owns the visibility
/// of items in attached groups; attached headings are always visible, and items before the first attached heading are left alone.
/// </summary>
public sealed class NavigationGroups
{
    /// <summary>The class a collapsible heading has, which shows its chevron and lets it take the pointer.</summary>
    public const string CollapsibleClass = "collapsible";

    /// <summary>The class a collapsed group's heading has.</summary>
    public const string CollapsedClass = "collapsed";

    private readonly ListBox _list;

    private readonly Dictionary<ListBoxItem, string> _headings = [];

    private readonly HashSet<string> _collapsed;

    /// <param name="collapsed">The keys of groups that start collapsed, such as those a person closed before the list was rebuilt.</param>
    public NavigationGroups( ListBox list, IEnumerable<string>? collapsed = null )
    {
        ArgumentNullException.ThrowIfNull( list );

        _list = list;
        _collapsed = new HashSet<string>( collapsed ?? [], StringComparer.Ordinal );

        // A virtualizing panel shows each item it realizes, which would undo a group closed before the list showed; a navigation list
        // is short, so every item stays realized.
        list.ItemsPanel = new FuncTemplate<Panel?>( ( ) => new StackPanel( ) );
        list.AddHandler( InputElement.KeyDownEvent, OnKey, RoutingStrategies.Tunnel );
        list.SelectionChanged += ( _, _ ) => UpdateVisibility( );
    }

    /// <summary>Raised after a group opens or closes, with its key; the list's owner can update the heading, such as with a summary.</summary>
    public event EventHandler<string>? Toggled;

    /// <summary>The keys of the collapsed groups.</summary>
    public IReadOnlySet<string> Collapsed => _collapsed;

    /// <summary>Makes <paramref name="heading"/> collapsible under <paramref name="key"/>; the items after it form its group.</summary>
    public void Attach( ListBoxItem heading, string key )
    {
        ArgumentNullException.ThrowIfNull( heading );

        _headings[heading] = key;
        heading.Classes.Add( CollapsibleClass );
        heading.AddHandler( InputElement.PointerPressedEvent, ( _, args ) => OnHeadingPressed( heading, key, args ), RoutingStrategies.Tunnel );
        heading.AddHandler( InputElement.PointerReleasedEvent, ( _, args ) => args.Handled = true, RoutingStrategies.Tunnel );

        UpdateVisibility( );
    }

    /// <summary>Forgets every attached heading but keeps which groups are collapsed, for a list that is about to be filled again.</summary>
    public void Clear( )
    {
        _headings.Clear( );
        UpdateVisibility( );
    }

    public bool IsCollapsed( string key ) => _collapsed.Contains( key );

    /// <summary>Opens or closes the group with <paramref name="key"/>, if it is attached.</summary>
    public void SetCollapsed( string key, bool collapsed )
    {
        var changed = collapsed ? _collapsed.Add( key ) : _collapsed.Remove( key );
        UpdateVisibility( );
        if ( !changed )
        {
            return;
        }

        Toggled?.Invoke( this, key );
    }

    /// <summary>The key of the group <paramref name="item"/> belongs to, or null for an item before every collapsible heading.</summary>
    public string? GroupOf( ListBoxItem item )
    {
        string? group = null;
        foreach ( var entry in Items( ) )
        {
            if ( _headings.TryGetValue( entry, out var key ) )
            {
                group = key;
            }

            if ( ReferenceEquals( entry, item ) )
            {
                return group;
            }
        }

        return null;
    }

    /// <summary>Opens the group of <paramref name="item"/>, so an item chosen by search, a link or code shows in the list.</summary>
    public void Reveal( ListBoxItem? item )
    {
        if ( item is not null && GroupOf( item ) is { } key )
        {
            SetCollapsed( key, false );
        }
    }

    /// <summary>The items of the group under <paramref name="heading"/>: those after it, up to the next collapsible heading.</summary>
    public IReadOnlyList<ListBoxItem> Members( ListBoxItem heading )
    {
        var members = new List<ListBoxItem>( );
        var inside = false;
        foreach ( var entry in Items( ) )
        {
            if ( _headings.ContainsKey( entry ) )
            {
                inside = ReferenceEquals( entry, heading );

                continue;
            }

            if ( inside )
            {
                members.Add( entry );
            }
        }

        return members;
    }

    private void OnHeadingPressed( ListBoxItem heading, string key, PointerPressedEventArgs args )
    {
        // Mouse selection happens on press and touch selection on release; consume both for every button.
        args.Handled = true;
        if ( !IsPrimaryPress( heading, args ) )
        {
            return;
        }

        SetCollapsed( key, !IsCollapsed( key ) );
    }

    private static bool IsPrimaryPress( ListBoxItem heading, PointerPressedEventArgs args )
    {
        var properties = args.GetCurrentPoint( heading ).Properties;

        return args.Pointer.Type switch
        {
            PointerType.Touch => true,
            PointerType.Mouse => properties.PointerUpdateKind == PointerUpdateKind.LeftButtonPressed,
            PointerType.Pen => properties.PointerUpdateKind == PointerUpdateKind.LeftButtonPressed && !properties.IsEraser,
            _ => false
        };
    }

    private void UpdateVisibility( )
    {
        bool? collapsed = null;
        foreach ( var item in Items( ) )
        {
            if ( _headings.TryGetValue( item, out var key ) )
            {
                collapsed = IsCollapsed( key );
                item.IsVisible = true;
                item.Classes.Set( CollapsedClass, collapsed.Value );
            }
            else if ( collapsed.HasValue )
            {
                item.IsVisible = !collapsed.Value || ReferenceEquals( item, _list.SelectedItem );
            }
        }

        UpdateTabTarget( );
    }

    private void UpdateTabTarget( )
    {
        // Avalonia 12.1.4 stores the active Tab element on the ListBox, not its items panel. Repair only the remembered target;
        // changing selection or focus here would interfere with an application clearing its selection.
        var active = KeyboardNavigation.GetTabOnceActiveElement( _list ) as InputElement;
        if ( CanTabTo( active ) )
        {
            return;
        }

        var target = _list.SelectedItem as ListBoxItem;
        if ( !CanTabTo( target ) )
        {
            target = Items( ).FirstOrDefault( CanTabTo );
        }

        KeyboardNavigation.SetTabOnceActiveElement( _list, target );
    }

    private static bool CanTabTo( InputElement? item ) =>
        item is { IsVisible: true, Focusable: true, IsEffectivelyEnabled: true } && KeyboardNavigation.GetIsTabStop( item );

    /// <summary>The list's items, whether it was filled through <see cref="ItemsControl.Items"/> or an items source.</summary>
    private IEnumerable<ListBoxItem> Items( ) => _list.ItemsView.OfType<ListBoxItem>( );

    /// <summary>Before the list moves, opens the group of the item the key moves to, so the move lands on it instead of past it.</summary>
    private void OnKey( object? sender, KeyEventArgs args )
    {
        const KeyModifiers NavigationModifiers = KeyModifiers.Shift | KeyModifiers.Control;

        if ( (args.KeyModifiers & ~NavigationModifiers) != KeyModifiers.None )
        {
            return;
        }

        Reveal( Destination( args.Key ) );
    }

    private ListBoxItem? Destination( Key key )
    {
        var items = Items( )
            .Where( item => !_headings.ContainsKey( item ) && item.Focusable )
            .ToList( );

        var current = items.FindIndex( item => item.IsFocused );
        if ( current < 0 )
        {
            current = items.FindIndex( item => item.IsSelected );
        }

        return key switch
        {
            Key.Down when current >= 0 && current + 1 < items.Count => items[current + 1],
            Key.Up when current > 0 => items[current - 1],
            Key.Home => items.FirstOrDefault( ),
            Key.End => items.LastOrDefault( ),
            // The StackPanel installed above does not navigate on PageUp/PageDown with wrapping disabled, so no group is crossed.
            _ => null
        };
    }
}
