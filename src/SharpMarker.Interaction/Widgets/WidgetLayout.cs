using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Widgets;

public sealed class WidgetBox( Widget widget, Rect2 bounds )
{
    public Widget Widget { get; } = widget;

    public Rect2 Bounds { get; internal set; } = bounds;

    internal DisplayNode? Node { get; set; }

    internal DisplayNode? Panel { get; set; }

    internal SliderVisual? Slider { get; set; }

    internal string? SliderLanguage { get; set; }

    /// <summary>The value the retained slider's readout was formatted from.</summary>
    internal float SliderValue { get; set; }

    internal WidgetVisual? Visual { get; set; }

    /// <summary>
    /// Takes over what an earlier box of the same id made. Each piece is checked against every input it was made from before it is used
    /// again: the node and panel against their layer, owner, bounds, opacity, language and visual, the visual against every field the widget
    /// paints, and the slider data against the track and the value its readout shows.
    /// </summary>
    internal void Keep( WidgetBox earlier )
    {
        Node = earlier.Node;
        Panel = earlier.Panel;
        Slider = earlier.Slider;
        SliderLanguage = earlier.SliderLanguage;
        SliderValue = earlier.SliderValue;
        Visual = earlier.Visual;
    }

    /// <summary>Drops the nodes made for another owner, whose keys no longer match.</summary>
    internal void ForgetNodes( )
    {
        Node = null;
        Panel = null;
    }
}

public sealed partial class WidgetLayout
{
    private Dictionary<string, WidgetBox> _boxes = new( StringComparer.Ordinal );

    /// <summary>The previous arrangement's boxes, so an unchanged widget keeps its retained visual when rows only move.</summary>
    private Dictionary<string, WidgetBox> _previous = new( StringComparer.Ordinal );

    private readonly System.Collections.Generic.List<WidgetBox> _order = [];

    private readonly System.Collections.Generic.List<(WidgetBox Box, string Id)> _islands = [];

    public IReadOnlyList<WidgetBox> Boxes => _order;

    private string? _owner;

    private readonly Dictionary<string, string> _keys = [];

    internal void Translate( Vector2 delta )
    {
        foreach ( var box in _order )
        {
            box.Bounds = box.Bounds.Translate( delta );
        }
    }

    public WidgetBox? Hit( Point2 point )
    {
        for ( var index = _order.Count - 1; index >= 0; index-- )
        {
            var box = _order[index];
            if ( box.Widget is Button or Toggle or Slider or Swatch or TextField or ColorField or Handle && box.Bounds.Contains( point ) )
            {
                return box;
            }
        }

        return null;
    }

    public WidgetBox? Find( string id ) => _boxes.GetValueOrDefault( id );

    public void Arrange( Widget root, Rect2 bounds )
    {
        if ( _keys.Count > 1024 )
        {
            _keys.Clear( );
        }

        (_previous, _boxes) = (_boxes, _previous);
        _boxes.Clear( );
        _order.Clear( );
        _islands.Clear( );
        Place( root, bounds );
        _previous.Clear( );
    }

    private void Place( Widget widget, Rect2 bounds )
    {
        if ( widget is Row { FitContent: true } compact )
        {
            var content = MathF.Min( bounds.Width,
                compact.Items.Sum( item => item.PreferredWidth ?? 48 ) + compact.Gap * Math.Max( 0, compact.Items.Length - 1 ) + 2 * compact.Padding );

            var left = bounds.Left + (bounds.Width - content) * compact.Align;
            bounds = new( left, bounds.Top, left + content, bounds.Bottom );
        }

        // A widget rebuilt equal to the one before keeps its box; a changed one keeps what the box made, which is checked before use.
        WidgetBox box;
        if ( _previous.TryGetValue( widget.Id, out var retained ) && (ReferenceEquals( retained.Widget, widget ) || retained.Widget.Equals( widget )) )
        {
            box = retained;
            box.Bounds = bounds;
        }
        else
        {
            box = new( widget, bounds );
            if ( retained is not null )
            {
                box.Keep( retained );
            }
        }

        _boxes.Add( widget.Id, box );
        _order.Add( box );
        if ( widget is Row { Panel: true } && !widget.Children.IsEmpty )
        {
            _islands.Add( (box, widget.Id + ":panel") );
        }

        var children = widget.Children;
        if ( widget is Row { Padding: > 0 } padded )
        {
            bounds = new( bounds.Left + padded.Padding, bounds.Top, MathF.Max( bounds.Left + padded.Padding, bounds.Right - padded.Padding ), bounds.Bottom );
        }

        if ( widget is Row { VerticalPadding: > 0 } verticallyPadded )
        {
            var top = bounds.Top + verticallyPadded.VerticalPadding;
            bounds = new( bounds.Left, top, bounds.Right, MathF.Max( top, bounds.Bottom - verticallyPadded.VerticalPadding ) );
        }

        if ( widget is Row { Packed: true } packed )
        {
            PlacePacked( children, bounds, packed.Gap );

            return;
        }

        if ( widget is Column or List && HasPreferredHeight( children ) )
        {
            PlaceStacked( children, bounds, widget is Column column ? column.Gap : 0 );

            return;
        }

        for ( var index = 0; index < children.Length; index++ )
        {
            var child = bounds;
            if ( widget is Row row )
            {
                var total = children.Sum( item => item.PreferredWidth ?? 48 );
                var start = 0f;
                for ( var before = 0; before < index; before++ )
                {
                    start += children[before].PreferredWidth ?? 48;
                }

                var available = MathF.Max( 0, bounds.Width - row.Gap * (children.Length - 1) );
                var left = bounds.Left + available * start / total + index * row.Gap;
                child = new( left, bounds.Top, left + available * (children[index].PreferredWidth ?? 48) / total, bounds.Bottom );
            }
            else if ( widget is Column or List )
            {
                var gap = widget is Column column ? column.Gap : 0;
                var height = MathF.Max( 0, bounds.Height - gap * (children.Length - 1) ) / children.Length;
                var top = bounds.Top + index * (height + gap);
                child = new( bounds.Left, top, bounds.Right, top + height );
            }

            Place( children[index], child );
        }
    }

    private static bool HasPreferredHeight( ImmutableArray<Widget> children )
    {
        foreach ( var child in children )
        {
            if ( child.PreferredHeight is not null )
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Fixed-width items keep their width from the left; flexible items share the rest of the row equally.</summary>
    private void PlacePacked( ImmutableArray<Widget> children, Rect2 bounds, float gap )
    {
        var fixedWidth = 0f;
        var flexible = 0;
        foreach ( var child in children )
        {
            fixedWidth += child.PreferredWidth ?? 0;
            flexible += child.PreferredWidth is null ? 1 : 0;
        }

        var spare = MathF.Max( 0, bounds.Width - fixedWidth - gap * Math.Max( 0, children.Length - 1 ) );
        var share = flexible == 0 ? 0 : spare / flexible;
        var left = bounds.Left;
        foreach ( var child in children )
        {
            var right = MathF.Min( bounds.Right, left + (child.PreferredWidth ?? share) );
            Place( child, new( left, bounds.Top, MathF.Max( left, right ), bounds.Bottom ) );
            left = right + gap;
        }
    }

    /// <summary>Rows with a preferred height keep it from the top; rows without one share the remaining height.</summary>
    private void PlaceStacked( ImmutableArray<Widget> children, Rect2 bounds, float gap )
    {
        var fixedHeight = 0f;
        var flexible = 0;
        foreach ( var child in children )
        {
            fixedHeight += child.PreferredHeight ?? 0;
            flexible += child.PreferredHeight is null ? 1 : 0;
        }

        var spare = MathF.Max( 0, bounds.Height - fixedHeight - gap * Math.Max( 0, children.Length - 1 ) );
        var share = flexible == 0 ? 0 : spare / flexible;
        var top = bounds.Top;
        foreach ( var child in children )
        {
            var bottom = top + (child.PreferredHeight ?? share);
            Place( child, new( bounds.Left, top, bounds.Right, bottom ) );
            top = bottom + gap;
        }
    }

    private void BuildPanels( DisplayListBuilder builder, string owner, NodeLayer layer, Rect2? panelBounds, float opacity )
    {
        if ( _order.Count == 0 )
        {
            return;
        }

        var root = _order[0];
        if ( owner == LocalNames.Toolbar && _islands.Count > 0 )
        {
            foreach ( var island in _islands )
            {
                AddPanel( builder, island.Box, owner, island.Id, layer, opacity );
            }
        }
        else
        {
            AddPanel( builder, root, owner, LocalNames.Panel, layer, opacity,
                panelBounds );
        }
    }

    private static readonly VeilVisual IslandVeil = new( 7, 140 );

    private readonly Dictionary<string, DisplayNode> _veils = [];

    /// <summary>Covers each island with a veil, after everything on it, so the whole island dims together.</summary>
    public void BuildVeils( DisplayListBuilder builder, string owner, NodeLayer layer, float opacity = 1 )
    {
        foreach ( var island in _islands )
        {
            if ( !_veils.TryGetValue( island.Id, out var node ) || node.Bounds != island.Box.Bounds || node.Opacity != opacity )
            {
                _veils[island.Id] = node =
                    new( new( layer, Key( owner, island.Id + LocalNames.Veil ), 0 ), island.Box.Bounds, NodeSpace.Screen, IslandVeil ) { Opacity = opacity };
            }

            builder.Add( node );
        }
    }

    private void AddPanel( DisplayListBuilder builder, WidgetBox box, string owner, string id, NodeLayer layer, float opacity, Rect2? panelBounds = null )
    {
        var node = box.Panel;
        var bounds = panelBounds ?? box.Bounds;
        var key = Key( owner, id );
        if ( node is null || node.Key.Layer != layer || node.Key.Owner != key || node.Bounds != bounds || node.Opacity != opacity ||
             node.Language != builder.ChromeLanguage )
        {
            box.Panel = node = new( new( layer, key, 0 ), bounds, NodeSpace.Screen, PanelVisual )
            {
                Opacity = opacity,
                Language = builder.ChromeLanguage
            };
        }

        builder.Add( node );
    }

    /// <param name="opacity">How strongly every node is laid down, below 1 while the idle toolbar is dimmed.</param>
    /// <param name="pickedFill">The fill the Fill color button shows, which follows the picker live as <paramref name="pickedColor"/> does.</param>
    /// <param name="pickedBackground">The background the Note color button shows, which follows the picker live the same way.</param>
    public void Build( DisplayListBuilder builder, string owner, NodeLayer layer, string? focus, string? pressed, UiText text,
        string? hover = null, string? activeSlider = null, float? rawFraction = null, Rgba? pickedColor = null, Rect2? panelBounds = null,
        float opacity = 1, Rgba? pickedFill = null, Rgba? pickedBackground = null )
    {
        if ( _owner != owner )
        {
            _keys.Clear( );
            _owner = owner;
            foreach ( var box in _order )
            {
                box.ForgetNodes( );
            }
        }

        BuildPanels( builder, owner, layer, panelBounds, opacity );

        foreach ( var box in _order )
        {
            if ( !Painted( box.Widget ) )
            {
                continue;
            }

            var state = new WidgetState( box.Widget.Id == focus, box.Widget.Id == pressed, box.Widget.Id == hover );
            var visual = Visual( box, state, activeSlider, rawFraction, pickedColor, pickedFill, pickedBackground, text );
            var node = box.Node;
            if ( node is null || node.Key.Layer != layer || node.Bounds != box.Bounds || node.Language != builder.ChromeLanguage ||
                 !ReferenceEquals( node.Payload, visual ) || node.Opacity != opacity )
            {
                node = new( new( layer, Key( owner, box.Widget.Id ), 0 ), box.Bounds, NodeSpace.Screen, visual )
                {
                    Opacity = opacity,
                    Language = builder.ChromeLanguage
                };
                box.Node = node;
            }

            builder.Add( node );
        }
    }

    private static bool Painted( Widget widget ) =>
        widget is Button or Toggle or Slider or Swatch or TextField or Separator or Tooltip or SectionHeader or Caption or ColorField or Handle &&
        widget.Children.IsEmpty;

    private readonly record struct WidgetState( bool Focused, bool Pressed, bool Hovered );

    /// <summary>The box's retained visual, replaced only when something it paints has changed.</summary>
    private static WidgetVisual Visual( WidgetBox box, WidgetState state, string? activeSlider, float? rawFraction, Rgba? pickedColor, Rgba? pickedFill,
        Rgba? pickedBackground, UiText text )
    {
        var widget = box.Widget;
        var value = widget is Slider slider ? widget.Id == activeSlider && rawFraction is { } ratio ? slider.At( ratio ) : slider.Value : ( float? ) null;
        var sliderData = SliderData( box, activeSlider, rawFraction, text );
        var label = widget switch
        {
            TextField field => field.Text,
            Tooltip tooltip => tooltip.Text,
            _ => widget.Label
        };

        var kind = widget.Kind;
        var isChecked = Checked( widget, pickedColor, pickedBackground );
        var color = Color( widget, pickedColor, pickedFill, pickedBackground );
        var detail = FieldDetail( widget, text.Paint );
        var mixed = widget is ColorField { Mixed: true };
        var centered = widget is Caption { Centered: true };
        var visual = box.Visual;
        if ( visual is not null &&
             visual.Kind == kind &&
             visual.Label == label &&
             visual.Focused == state.Focused &&
             visual.Pressed == state.Pressed &&
             visual.Value == value &&
             visual.Slider == sliderData &&
             visual.Hovered == state.Hovered &&
             visual.Checked == isChecked &&
             visual.Color == color &&
             visual.Detail == detail &&
             visual.Mixed == mixed &&
             visual.Centered == centered &&
             HasWidgetLook( visual, widget ) )
        {
            return visual;
        }

        visual = new( kind, label, widget.Enabled, state.Focused, state.Pressed, value,
            sliderData )
        {
            IconKey = widget.IconKey,
            Opens = widget.Opens,
            Hovered = state.Hovered,
            Checked = isChecked,
            Destructive = widget.Destructive,
            Shortcut = widget.Shortcut,
            Color = color,
            Detail = detail,
            Mixed = mixed,
            Look = widget.Look,
            Current = widget.Current,
            Centered = centered,
            Warning = widget.Warning
        };

        box.Visual = visual;

        return visual;
    }

    /// <summary>Whether a retained visual still shows what the widget itself says about its look.</summary>
    private static bool HasWidgetLook( WidgetVisual visual, Widget widget ) => visual.Enabled == widget.Enabled && visual.IconKey == widget.IconKey &&
                                                                         visual.Destructive == widget.Destructive && visual.Shortcut == widget.Shortcut &&
                                                                         visual.Look == widget.Look && visual.Current == widget.Current &&
                                                                         visual.Opens == widget.Opens && visual.Warning == widget.Warning;

    private static string? FieldDetail( Widget widget, PaintText text )
    {
        if ( widget is not ColorField field )
        {
            return null;
        }

        return text.ColorValue( field.Value, field.Mixed );
    }

    private static Rgba? Color( Widget widget, Rgba? pickedColor, Rgba? pickedFill, Rgba? pickedBackground ) => widget switch
    {
        ColorField field => field.Value,
        _ when widget.Id == TokenNames.Picker => pickedColor ?? widget.Color,
        _ when widget.Id == WidgetIds.FillColor => pickedFill ?? widget.Color,
        _ when widget.Id == WidgetIds.BackgroundColor => pickedBackground ?? widget.Color,
        _ => widget.Color
    };

    private static bool? Checked( Widget widget, Rgba? pickedColor, Rgba? pickedBackground ) => widget switch
    {
        Toggle toggle when pickedBackground is { } background && IsNoteColor( toggle ) => toggle.Color == background,
        Toggle toggle => toggle.Checked,
        Swatch swatch => pickedColor is { } chosen ? chosen == swatch.Color : swatch.Selected,
        _ => null
    };

    /// <summary>A note colour chip, ticked by the background the Note color button shows while the picker previews it.</summary>
    private static bool IsNoteColor( Toggle toggle ) => toggle.Id.StartsWith( WidgetIds.Note, StringComparison.Ordinal );

    private static readonly WidgetVisual PanelVisual = new( WidgetKinds.Panel, "" );

    private string Key( string owner, string id )
    {
        if ( !_keys.TryGetValue( id, out var key ) )
        {
            key = owner + ":" + id;
            _keys.Add( id, key );
        }

        return key;
    }
}

file static class LocalNames
{
    internal const string Panel = "panel";

    internal const string Toolbar = "toolbar";

    internal const string Veil = ":veil";
}
