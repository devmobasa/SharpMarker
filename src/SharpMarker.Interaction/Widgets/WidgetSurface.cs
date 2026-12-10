using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Interaction.Widgets;

/// <summary>Retains focus, hover and capture across layout rebuilds; delegates document changes to the owner.</summary>
public partial class WidgetSurface : IDodging, ILocalizedCommandRefusal
{
    public virtual bool IsTransitioning => false;

    public virtual void SettleMotion( )
    {
    }

    private readonly IWidgetSurfaceContext _app;

    private readonly TooltipState _tooltip;

    protected virtual bool SuppressTooltips => false;

    private Widget? _root;

    private bool _keyboardFocus;

    private string? _hover;

    public long KeyboardFocusVersion { get; private set; }

    /// <summary>The press, grip, slider drag or value entry under way; only <see cref="Gesture"/> changes it.</summary>
    private WidgetGesture _gesture = WidgetGesture.Idle;

    /// <summary>A slider owns a drag or value entry; Escape cancels it before navigating out of a popup.</summary>
    protected bool HasValueEdit => _gesture.Slider is not null;

    /// <summary>A value is typed or a slider or the grip is dragged: a right press meanwhile belongs to that gesture and opens no menu.</summary>
    protected bool HoldsGesture => HasValueEdit || _gesture is MovingGrip;

    /// <summary>The grip or a slider is held, or an edit is: a step that begins and commits its own edit must wait for it.</summary>
    private bool IsHeld => _gesture is MovingGrip or DraggingSlider || _gesture.Edit is not null;

    /// <summary>The slider whose value is typed; none otherwise.</summary>
    private string? Entry => (_gesture as TypingValue)?.Typed.Id;

    /// <summary>The only writer of the gesture.</summary>
    private void Gesture( WidgetGestureEvent change ) => _gesture = _gesture.After( change );

    public virtual int PointerOrder => Entry is not null ? 60 : StackOrder;

    // The public ownership fixture constructs this engine with the public context; production subclasses use the typed constructor.
    public WidgetSurface( WidgetContext app, string id, Widget root, Rect2 bounds, bool modal = false )
        : this( ( IWidgetSurfaceContext ) app, id, root, bounds, modal )
    {
    }

    internal WidgetSurface( IWidgetSurfaceContext app, string id, Widget root, Rect2 bounds, bool modal = false )
    {
        _app = app;
        Id = new( id );
        Modal = modal;
        _tooltip = new( app.Clock );
        Arrange( root, bounds );
    }

    public SurfaceId Id { get; }

    /// <summary>Standalone chrome menus paint over their source chips, as other modal context menus do.</summary>
    protected virtual NodeLayer PaintLayer => NodeLayer.Chrome;

    protected bool Modal { get; }

    public string? Focus { get; private set; }

    public virtual SurfaceTraits Traits => SurfaceTraits.AcceptsKeys |
                                           (Entry is null ? SurfaceTraits.None : SurfaceTraits.AcceptsText) |
                                           (Modal ? SurfaceTraits.Modal | SurfaceTraits.DismissOnOutsidePress :
                                               Entry is not null ? SurfaceTraits.Modal : SurfaceTraits.None);

    public virtual int StackOrder => Modal ? 40 : 30;

    public virtual bool WantsKeys => Modal || _keyboardFocus || Entry is not null;

    public virtual string CommandRefusal( UiText text ) => text.Feedback.ClosePanel;

    public WidgetLayout Layout { get; } = new( );

    public virtual float CoordinateScale => 1;

    protected Size2 LayoutSize => SurfaceCoordinates.Scale( _app.Viewport.Size, 1 / CoordinateScale );

    public Rect2 ScreenBounds => SurfaceCoordinates.Scale( Bounds, CoordinateScale );

    /// <summary>A panel or bar of widgets slides aside from a stroke that comes near it, as other floating chrome does.</summary>
    public Rect2? Resting => Bounds.IsEmpty ? null : ScreenBounds;

    /// <summary>How far the surface is drawn and hit from where it rests while it slides aside.</summary>
    public Vector2 Shift { get; private set; }

    protected Rect2 Bounds { get; private set; }

    protected virtual string? FooterText => null;

    /// <summary>How far a list root is scrolled, so a rebuilt list can keep its place.</summary>
    protected int ListOffset => _root is List list ? list.Offset : 0;

    protected float FooterHeight => FooterText is null ? 0 : 28;

    /// <summary>The tooltip owner of a compact slider's value chip: the slider's id with this suffix.</summary>
    protected const string ValueSuffix = "#value";

    /// <summary>Whether Ctrl+Shift+click on a command's button or row asks for the command's new shortcut, as on the toolbar and its menus.</summary>
    protected virtual bool RebindsShortcuts => false;

    /// <summary>The size whose free travel across the output a grip drag maps to the saved position.</summary>
    protected virtual Size2 DragExtent => new( Bounds.Width, Bounds.Height );

    private readonly ScrollAccumulator _wheel = new( );

    private readonly ScrollAccumulator _ringWheel = new( );

    public TextInputSnapshot? TextInput => EntryBounds( ) is { } bounds && _gesture is TypingValue typing ? new( typing.Buffer, bounds ) : null;

    private DisplayNode? _footerNode;

    protected virtual Rgba? PaintedColor => null;

    protected virtual Rgba? PaintedFill => null;

    protected virtual Rgba? PaintedBackground => null;

    /// <summary>How strongly the surface's widgets are laid down, below 1 while the idle toolbar is dimmed.</summary>
    protected virtual float Opacity => 1;
}
