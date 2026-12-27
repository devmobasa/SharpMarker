using System.Collections.Immutable;
using System.Runtime.InteropServices;
using Wayscriber.Domain;

namespace Wayscriber.Interaction.Runtime.Core;

public enum NodeLayer
{
    Background, Document, Live, Presentation, Chrome, Overlay
}

public enum NodeSpace
{
    World, Screen
}

public readonly record struct NodeKey( NodeLayer Layer, string Owner, long Local, ShapeId? Shape = null );

public sealed record DisplayNode( NodeKey Key, Rect2 Bounds, NodeSpace Space, object Payload )
{
    /// <summary>A render-only chrome hint. It is absent on drawing text, live text edits and exports.</summary>
    public string? Language { get; init; }

    /// <summary>How strongly the node is laid over what is under it, from 0 to 1; the idle toolbar is dimmed this way.</summary>
    public float Opacity { get; init; } = 1;

    /// <summary>How far the node is drawn from its bounds, for chrome that slides aside from a stroke; it is hit there too.</summary>
    public Vector2 Offset { get; init; }

    public float CoordinateScale { get; init; } = 1;

    /// <summary>Bounds in the coordinates of the payload; Bounds itself remains in output coordinates.</summary>
    public Rect2 DrawingBounds => CoordinateScale == 1 ? Bounds : SurfaceCoordinates.Scale( Bounds, 1 / CoordinateScale );
}

public sealed record LayoutContext( Size2 Viewport );

public sealed class DisplayListBuilder
{
    private const int LayerCount = ( int ) NodeLayer.Overlay + 1;

    public string? ChromeLanguage { get; set; }

    private static bool IsChromeText( DisplayNode node ) =>
        (node.Key.Layer >= NodeLayer.Chrome || node.Payload is SizeBadgeVisual or ChipVisual) && node.Payload is not TextCaretVisual;

    private readonly List<DisplayNode> _nodes = [];

    private readonly int[] _layerCounts = new int[LayerCount];

    private readonly HashSet<NodeKey> _keys = [];

    /// <summary>The shift of the surface whose nodes are being added, which each node it adds is drawn by.</summary>
    public Vector2 Offset { get; set; }

    public float CoordinateScale { get; set; } = 1;

    private Dictionary<NodeKey, TransformedNode> _transformed = [];

    private Dictionary<NodeKey, TransformedNode> _previous = [];

    private readonly record struct TransformedNode( DisplayNode Source, DisplayNode Shown );

    internal void Clear( )
    {
        _nodes.Clear( );
        Array.Clear( _layerCounts );
        _keys.Clear( );
        Offset = default;
        CoordinateScale = 1;
        (_previous, _transformed) = (_transformed, _previous);
        _transformed.Clear( );
    }

    public void Add( DisplayNode node )
    {
        var layer = ( int ) node.Key.Layer;
        ArgumentOutOfRangeException.ThrowIfNegative( layer );
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual( layer, LayerCount );
        if ( !_keys.Add( node.Key ) )
        {
            throw new ArgumentException( "Display node keys must be unique.", nameof( node ) );
        }

        _nodes.Add( Transform( node ) );
        _layerCounts[layer]++;
    }

    private DisplayNode Transform( DisplayNode node )
    {
        var language = IsChromeText( node ) ? ChromeLanguage : null;
        if ( Offset == default && CoordinateScale == 1 && language == node.Language )
        {
            return node;
        }

        var offset = node.Offset + Offset;
        if ( !_previous.TryGetValue( node.Key, out var retained ) ||
             retained.Source != node ||
             retained.Shown.CoordinateScale != CoordinateScale ||
             retained.Shown.Language != language ||
             retained.Shown.Offset != offset )
        {
            var shown = node with
            {
                Bounds = SurfaceCoordinates.Scale( node.Bounds, CoordinateScale ),
                CoordinateScale = CoordinateScale,
                Language = language,
                Offset = offset
            };
            retained = new( node, shown );
        }

        _transformed.Add( node.Key, retained );

        return retained.Shown;
    }

    public ImmutableArray<DisplayNode> Build( )
    {
        var result = new DisplayNode[_nodes.Count];
        Span<int> next = stackalloc int[LayerCount];
        var start = 0;
        for ( var layer = 0; layer < next.Length; layer++ )
        {
            next[layer] = start;
            start += _layerCounts[layer];
        }

        foreach ( var node in _nodes )
        {
            result[next[( int ) node.Key.Layer]++] = node;
        }

        return ImmutableCollectionsMarshal.AsImmutableArray( result );
    }
}

public sealed record WidgetVisual(
    WidgetKind Kind,
    string Label,
    bool Enabled = true,
    bool Focused = false,
    bool Pressed = false,
    float? Value = null,
    SliderVisual? Slider = null )
{
    /// <summary>The action's name when its painted label is only a symbol.</summary>
    public string? AccessibleName { get; init; }

    /// <summary>A font sample or a search's emphasis; see <see cref="LabelDecoration"/>.</summary>
    public LabelDecoration? Decoration { get; init; }

    /// <summary>A font-picker preview's own face; other chrome keeps the UI font.</summary>
    public FontPreviewVisual? FontPreview => Decoration as FontPreviewVisual;

    /// <summary>The label in pieces with the parts a search matched emphasised; empty when nothing in the label matched.</summary>
    public ImmutableArray<LabelRun> Emphasis => Decoration is LabelEmphasis emphasis ? emphasis.Runs : [];

    public string? FontFamily => FontPreview?.Family;

    public HelpStyleVisual? HelpStyle { get; init; }

    public string? Shortcut { get; init; }

    public bool Destructive { get; init; }

    /// <summary>The label sits in the middle of its bounds instead of at the left, as in the zoom pill.</summary>
    public bool Centered { get; init; }

    /// <summary>The confirming action, such as Done: painted green, opposite a destructive one.</summary>
    public bool Positive { get; init; }

    /// <summary>A notice's main action, such as the one that resolves a Decision: painted on the accent, ahead of the quieter rest.</summary>
    public bool Primary { get; init; }

    public string? IconKey { get; init; }

    public bool Hovered { get; init; }

    /// <summary>The control sits in the column in use now, such as the current layout's column of a grid; painted with a faint accent tint.</summary>
    public bool Current { get; init; }

    public bool? Checked { get; init; }

    public bool Mixed { get; init; }

    public Rgba? Color { get; init; }

    /// <summary>Secondary text: a menu row's live summary, a colour's hex value or a panel header's muted detail.</summary>
    public string? Detail { get; init; }

    public Widgets.WidgetLook Look { get; init; }

    /// <summary>This row drawn as a row of a key list, as Help's are, for a list in a folder that does not depend on Widgets.</summary>
    public WidgetVisual AsListRow( ) => this with { Look = Widgets.WidgetLook.ListRow };

    /// <summary>This hint drawn as a list's footer, a rule and then one quiet line, as Help, the palette and the canvas menu end.</summary>
    public WidgetVisual AsListFooter( ) => this with { Look = Widgets.WidgetLook.Action };

    /// <summary>The row opens a submenu; painted as a chevron after its summary.</summary>
    public bool Opens { get; init; }

    /// <summary>A search field holds text, so it shows a button that clears it.</summary>
    public bool Clearable { get; init; }

    /// <summary>Something needs attention, such as a colour hard to see on the board: painted as a small orange dot.</summary>
    public bool Warning { get; init; }
}

/// <summary>Resolved Help paint values; configuration parsing and effective limits stay in Interaction.</summary>
public sealed record HelpStyleVisual( float FontScale, float BorderWidth, Rgba? Background, Rgba? BorderColor, Rgba? TextColor )
{
    public string? FontFamily { get; init; }
}

/// <summary>A font-picker sample carries its own finished text and its requested face.</summary>
public sealed record TextWeightVisual( string Family, int Weight ) : LabelDecoration;

public sealed record FontPreviewVisual( string Family, string Sample ) : LabelDecoration;

/// <summary>A small picture of a scene for the scene list, with the size of the output its drawing coordinates fill.</summary>
public sealed record SceneThumbnailVisual( Scene Scene, Backdrop Backdrop, Size2 Reference )
{
    /// <summary>The unzoomed scene area shown by its monitors; null uses the reference size at the scene origin.</summary>
    public Rect2? Frame { get; init; }
}

/// <summary>A translucent cover over a chrome island, such as the toolbar while Spotlight dims everything else.</summary>
public sealed record VeilVisual( float Radius, byte Alpha );

public enum SliderPresentation
{
    Track, Meter, Stepper
}

public sealed record SliderVisual(
    float Minimum,
    float Maximum,
    float Fraction,
    float DisplayScale,
    ImmutableArray<float> Ticks,
    Widgets.SliderCurve Curve = Widgets.SliderCurve.Linear,
    string Unit = "px",
    bool Inline = false,
    bool Mixed = false,
    bool Compact = false )
{
    public string Readout { get; init; } = "";

    public SliderPresentation Presentation { get; init; }
}

/// <summary>
/// A compact slider's typing box, under its value chip: the setting's name, the digits typed so far or the current ones selected,
/// the unit after them, and how to finish.
/// </summary>
public sealed record ValueEntryVisual( string Title, string Typed, string Current, string Unit )
{
    public string Hint { get; init; } = "";
}

public sealed record TextCaretVisual( Affine2 Transform, Point2 Position, float Height, bool Visible, string Preedit, TextStyle TextStyle, Style Style );

/// <summary>The corners of one selected object's box.</summary>
public readonly record struct SelectionOutline( Point2 TopLeft, Point2 TopRight, Point2 BottomRight, Point2 BottomLeft );

public sealed record SelectionFrameVisual( Point2 TopLeft, Point2 TopRight, Point2 BottomRight, Point2 BottomLeft, Point2? RotateHandle )
{
    /// <summary>A box around each selected object, a group counting as one, when several are selected.</summary>
    public ImmutableArray<SelectionOutline> Objects { get; init; } = [];

    public Point2 Corner( int index ) => index switch
    {
        0 => TopLeft,
        1 => TopRight,
        2 => BottomRight,
        3 => BottomLeft,
        _ => throw new ArgumentOutOfRangeException( nameof( index ) )
    };
}

public sealed record ImageCropVisual( ImageShape Original, ImageShape Cropped );

public sealed record TextSelectionVisual( Affine2 Transform, ImmutableArray<Rect2> Rectangles, bool Underline );

/// <summary>The dashed frame around text being edited, in the text's own coordinates, so it turns and scales with it.</summary>
public sealed record TextFrameVisual( Affine2 Transform, Rect2 Box );

/// <summary>
/// The radial menu around its centre (<see cref="RadialMenuLayout"/>): the eight tools, the open group's tools, the colours, the size
/// gauge when the tool has a size, and in the centre the current tool ringed in its colour. It is drawn at <see cref="Scale"/>, below 1
/// on an output too small for the whole menu.
/// </summary>
public sealed record RadialMenuVisual(
    Point2 Center,
    ImmutableArray<RadialChoiceVisual> Tools,
    int? Expanded,
    ImmutableArray<RadialChoiceVisual> Children,
    ImmutableArray<RadialSwatchVisual> Colors,
    RadialSizeVisual? Size,
    string ToolIcon,
    Rgba ToolColor,
    bool CenterHovered,
    float Scale = 1 )
{
    public bool SameAs( RadialMenuVisual other ) => Center == other.Center &&
                                                    Scale == other.Scale &&
                                                    Expanded == other.Expanded &&
                                                    Size == other.Size &&
                                                    ToolIcon == other.ToolIcon &&
                                                    ToolColor == other.ToolColor &&
                                                    CenterHovered == other.CenterHovered &&
                                                    Tools.SequenceEqual( other.Tools ) &&
                                                    Children.SequenceEqual( other.Children ) &&
                                                    Colors.SequenceEqual( other.Colors );
}

/// <summary>A tool or group on the ring: its name, icon and key, whether it is the current tool or holds it, and whether it is hovered.</summary>
public sealed record RadialChoiceVisual( string Label, string Icon, string? Key, bool Active, bool Hovered, bool Opens );

/// <summary>A colour on the ring; a recent colour, after the palette, is drawn a little shorter.</summary>
public sealed record RadialSwatchVisual( Rgba Color, bool Recent, bool Active, bool Hovered )
{
    public string Label { get; init; } = "";
}

/// <summary>The size gauge: where the size sits along it, the size as the toolbar shows it, and whether it is hovered or dragged.</summary>
public sealed record RadialSizeVisual( float Fraction, string Value, bool Hovered, bool Dragging );

/// <summary>Wayscriber's Pen feel popover: its panel, where the caret points at the chip, whether it opens above it, and its settings.</summary>
public sealed record PenFeelVisual( Rect2 Panel, float CaretX, bool Above, ImmutableArray<PenFeelMeter> Meters )
{
    public string Title { get; init; } = "";
}

/// <summary>The tour card: its panel, where the tour stands, the step's title, its text in lines, its tasks, and the button that goes on.</summary>
public sealed record TourCardVisual(
    Rect2 Panel,
    string Eyebrow,
    string Title,
    ImmutableArray<string> Body,
    ImmutableArray<TourTaskVisual> Tasks,
    string NextLabel )
{
    public string SkipLabel { get; init; } = "";

    public string? BackLabel { get; init; }

    public string? LaterLabel { get; init; }

    public string? SkipImportLabel { get; init; }

    /// <summary>The button held down, if any.</summary>
    public string? Pressed { get; init; }
}

/// <summary>A task on the tour card: what to do, the key for it when it has one, and whether it is done.</summary>
public sealed record TourImportPreview( int Settings, int Drawings, string Command, string DryRunCommand );

public sealed record TourTaskVisual( string Label, string? Key, bool Done )
{
    public bool ShowCheck { get; init; } = true;
}

/// <summary>
/// One Pen feel setting: its name, the chosen level's name and hint, the level, which lights the Off stop and that many bars, the
/// level under the pointer, and for smoothing the preview line raw and as the next stroke's smoothing finishes it.
/// </summary>
public sealed record PenFeelMeter(
    string Title,
    string Level,
    string Hint,
    int Lit,
    int Bars,
    int? Hovered,
    ImmutableArray<Point2> Raw,
    ImmutableArray<Point2> Smoothed );
