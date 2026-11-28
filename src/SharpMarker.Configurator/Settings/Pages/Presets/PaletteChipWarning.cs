using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using SharpMarker.Domain;

namespace SharpMarker.Configurator;

/// <summary>
/// A palette chip's readability: while its colour is hard to see on the default whiteboard or blackboard, as <see cref="InkContrast"/>
/// judges it, a small orange dot sits on the chip's corner and the tooltip and help text name the board. No colour is hard to see on
/// both.
/// </summary>
internal sealed class PaletteChipWarning
{
    internal const string DotSuffix = ColorControlNames.WarningSuffix;

    private const double DotSize = 10;

    /// <summary>The dot overlaps the chip's corner by this much.</summary>
    private const double DotOverlap = 3;

    internal static readonly IBrush DotFill = new ImmutableSolidColorBrush( Color.FromRgb( 255, 128, 32 ) );

    private static readonly IBrush DotEdge = CompanionTheme.Brushes.Page;

    private readonly PresetsText _text;

    private readonly ColorField _field;

    private readonly Ellipse _dot;

    private Rgba _color;

    /// <summary>The colour's name: its label, its keyed slot's name or its hex; null until the card names it.</summary>
    private string? _name;

    /// <summary>The overlay keys that choose this colour, for the first eight colours; empty otherwise.</summary>
    private string _keys = "";

    internal PaletteChipWarning( PresetsText text, ColorField field )
    {
        _text = text;
        _field = field;
        _dot = new Ellipse
        {
            Name = field.Name + DotSuffix,
            Width = DotSize,
            Height = DotSize,
            Fill = DotFill,
            Stroke = DotEdge,
            StrokeThickness = 2,
            IsHitTestVisible = false,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness( 0, -DotOverlap, -DotOverlap, 0 ),
            IsVisible = false
        };

        View = new Grid { Children = { field, _dot } };
    }

    internal Control View { get; }

    internal bool Warns => _dot.IsVisible;

    /// <summary>
    /// Shows a colour's name, or its hex until it has one, as the chip's tooltip, with the keys that choose it and the board it is hard
    /// to see on, and the dot while it is.
    /// </summary>
    internal void Show( Rgba color )
    {
        _color = color;
        ShowTip( );
    }

    /// <summary>Names the colour and the overlay keys that choose it in the tooltip; the keys are empty when none do.</summary>
    internal void ShowKeys( string name, string keys )
    {
        _name = name;
        _keys = keys;
        ShowTip( );
    }

    private void ShowTip( )
    {
        var hex = StyleColors.Hex( _color );
        var label = Label( hex );
        var warning = Warning( _color );
        _dot.IsVisible = warning is not null;
        AutomationProperties.SetHelpText( _field, warning );
        if ( warning is null )
        {
            ToolTip.SetTip( _field, label );

            return;
        }

        ToolTip.SetTip( _field, _text.ChipWarning( label, warning ) );
    }

    private string Label( string hex )
    {
        var name = _name ?? hex;

        return _keys.Length == 0 ? name : _text.KeyedColor( name, _keys );
    }

    private string? Warning( Rgba color )
    {
        if ( InkContrast.IsHardToSee( color, BoardColors.Whiteboard ) )
        {
            return _text.HardToSeeOnWhiteboard;
        }

        if ( InkContrast.IsHardToSee( color, BoardColors.Blackboard ) )
        {
            return _text.HardToSeeOnBlackboard;
        }

        return null;
    }
}
