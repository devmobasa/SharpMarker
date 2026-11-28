using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;

namespace Tessera;

/// <summary>
/// Two to five short choices in one strip of equal segments, the chosen one raised. The strip is one tab stop; Left and Right,
/// Home and End move the choice, as in a radio group. Each segment is a <see cref="ToggleButton"/> in the kit's segment theme.
/// </summary>
public sealed class SegmentedControl : Border
{
    private readonly UniformGrid _strip = new( ) { Rows = 1 };

    private readonly List<ToggleButton> _segments = [];

    private int _selectedIndex = -1;

    /// <param name="contents">Each segment's content: a caption, or a control such as an icon beside a caption.</param>
    public SegmentedControl( TesseraKit kit, IEnumerable<object> contents )
    {
        ArgumentNullException.ThrowIfNull( kit );
        ArgumentNullException.ThrowIfNull( contents );

        kit.StyleSegmentTrack( this );
        HorizontalAlignment = HorizontalAlignment.Left;
        Child = _strip;
        KeyboardNavigation.SetTabNavigation( _strip, KeyboardNavigationMode.Once );

        foreach ( var content in contents )
        {
            AddSegment( kit, content );
        }

        _strip.AddHandler( KeyDownEvent, OnKey, RoutingStrategies.Bubble );
        ShowSelection( );
    }

    /// <summary>Raised when <see cref="SelectedIndex"/> changes, by the person or by code.</summary>
    public event EventHandler? SelectionChanged;

    public IReadOnlyList<ToggleButton> Segments => _segments;

    /// <summary>The chosen segment's index, or -1 when none is chosen.</summary>
    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            var index = Math.Clamp( value, -1, _segments.Count - 1 );
            if ( index == _selectedIndex )
            {
                ShowSelection( );

                return;
            }

            _selectedIndex = index;
            ShowSelection( );
            SelectionChanged?.Invoke( this, EventArgs.Empty );
        }
    }

    private void AddSegment( TesseraKit kit, object content )
    {
        var segment = new ToggleButton { Content = content, Theme = kit.Segment, HorizontalAlignment = HorizontalAlignment.Stretch };
        if ( content is string caption )
        {
            AutomationProperties.SetName( segment, caption );
        }

        var index = _segments.Count;
        segment.Click += ( _, _ ) => SelectedIndex = index;

        _segments.Add( segment );
        _strip.Children.Add( segment );
    }

    /// <summary>Checks the chosen segment only. A click on the chosen one would otherwise uncheck it.</summary>
    private void ShowSelection( )
    {
        for ( var index = 0; index < _segments.Count; index++ )
        {
            _segments[index].IsChecked = index == _selectedIndex;
        }

        var active = _selectedIndex >= 0 ? _segments[_selectedIndex] : _segments.FirstOrDefault( );
        KeyboardNavigation.SetTabOnceActiveElement( _strip, active );
    }

    private void OnKey( object? sender, KeyEventArgs args )
    {
        if ( _segments.Count == 0 || args.Source is not ToggleButton current )
        {
            return;
        }

        var from = _segments.IndexOf( current );
        int? to = args.Key switch
        {
            Key.Left => (from - 1 + _segments.Count) % _segments.Count,
            Key.Right => (from + 1) % _segments.Count,
            Key.Home => 0,
            Key.End => _segments.Count - 1,
            _ => null
        };

        if ( to is not { } target )
        {
            return;
        }

        SelectedIndex = target;
        _segments[target].Focus( NavigationMethod.Directional );
        args.Handled = true;
    }
}
