using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Interaction.Widgets;

namespace SharpMarker.Interaction.Menus;

/// <summary>
/// Wayscriber's radial menu around the pointer (<see cref="RadialMenuLayout"/>). A click on a tool or colour applies it and closes the
/// menu; Shapes and Notes open their tools on hover or click. The size gauge drags, and the wheel anywhere steps the size, with the
/// menu open. Opened by a middle press, it is a marking menu: once the pointer travels 30 px, releasing picks by direction alone, and
/// it shows only after 220 ms, so a quick flick never flashes it. Releasing without travel keeps it open to click. Escape, the centre
/// or a press outside closes it and draws nothing; a right press closes it and opens the canvas menu there instead, and any other key
/// closes it and goes where it would have gone without the menu: into the text being typed, or else to the shortcuts. Colours and
/// sizes apply as the toolbar's do: to the text being typed, the selection, or the next drawing.
/// </summary>
internal sealed class RadialMenuSurface : ISurface
{
    internal static readonly SurfaceId SurfaceId = new( LocalNames.RadialMenu );

    internal static readonly TimeSpan PaintDelay = TimeSpan.FromMilliseconds( 220 );

    /// <summary>Wayscriber's light dim over everything under the menu, about 20%.</summary>
    private const byte VeilAlpha = 51;

    private ImmutableArray<RadialSlice> Slices => _app.UiText.Radial.Slices;

    private readonly RadialMenuContext _app;

    private readonly Point2 _press;

    private readonly long _paintAt;

    private readonly ScrollAccumulator _wheel = new( );

    /// <summary>The middle press that opened the menu is still down, so its release may pick.</summary>
    private bool _held;

    private bool _armed;

    private bool _painted;

    private RadialHit _hover = new( RadialPart.None );

    private int? _expanded;

    private StyleEditSession? _size;

    private Slider? _sizeSlider;

    private DisplayNode? _node;

    private DisplayNode? _veil;

    internal RadialMenuSurface( RadialMenuContext app, Point2 press, bool held )
    {
        _app = app;
        _press = press;
        _held = held;
        _painted = !held;
        _paintAt = app.Clock.After( PaintDelay );
    }

    public SurfaceId Id => SurfaceId;

    public SurfaceTraits Traits => SurfaceTraits.Modal | SurfaceTraits.AcceptsKeys | SurfaceTraits.DismissOnOutsidePress | SurfaceTraits.Context |
                                   SurfaceTraits.ClosesOnLanguageChange | SurfaceTraits.ServesDrawing;

    public int StackOrder => 50;

    public bool WantsKeys => true;

    internal Point2 Center => RadialMenuLayout.Place( _press, _app.Size );

    internal float Scale => RadialMenuLayout.Fit( _app.Size );

    internal bool Painted => _painted || _app.Clock.Timestamp >= _paintAt;

    internal int? Expanded => _expanded;

    /// <summary>The menu dims the whole output and takes the wheel anywhere on it.</summary>
    public bool Contains( Point2 point ) => true;

    public string Cursor( Point2 point ) => Painted &&
                                            Hit( point )
                                                .Part !=
                                            RadialPart.None
        ? "pointer"
        : "default";

    /// <summary>
    /// The wheel and the middle button anywhere; the left button on a choice. A left press elsewhere closes the menu, and a right press
    /// closes it and reaches the canvas, through the router's outside press. While the size gauge is dragged the menu has the pointer,
    /// so a right or middle press then reaches <see cref="Handle"/>: it cancels the drag and closes the menu.
    /// </summary>
    public Claim ClaimPointer( Point2 point, MouseButton? button ) => button switch
    {
        null or MouseButton.Middle => Claim.Consume,
        MouseButton.Left when Hit( point )
                                  .Part !=
                              RadialPart.None => Claim.Capture,
        _ => Claim.None
    };

    public bool AllowsShortcuts( KeyEvent key ) => true;

    public Outcome? HandleCommand( string name )
    {
        var closed = Close( );
        if ( name == CommandNames.ToggleRadialMenu )
        {
            _app.KeyUsed( );

            return closed;
        }

        return closed with { Handled = false };
    }

    public Outcome Handle( InputEvent input ) => input switch
    {
        PointerButton { Button: MouseButton.Left, Pressed: true } press => Press( press.Position ),
        PointerButton { Button: MouseButton.Left, Pressed: false } => EndSize( commit: true ),
        PointerButton { Button: MouseButton.Middle or MouseButton.Right, Pressed: true } => Close( ),
        PointerButton { Button: MouseButton.Middle, Pressed: false } release => _held ? Release( release.Position ) : Outcome.Consumed,
        PointerMoved moved => Move( moved.Position ),
        PointerLeft => Leave( ),
        Scrolled scroll => Wheel( scroll ),
        KeyEvent { Pressed: true } key => Key( key ),
        KeyEvent => Outcome.Consumed,
        InteractionCanceled => EndSize( commit: false ),
        FocusChanged { Gained: false } => Close( ),
        _ => Outcome.Ignored
    };

    private RadialHit Hit( Point2 point )
    {
        var hit = RadialMenuLayout.HitTest( Center, point, _expanded, _app.Colors.Length, Slices, Scale );

        return hit.Part == RadialPart.Size && _app.SizeSlider is null ? new( RadialPart.None ) : hit;
    }

    /// <summary>
    /// As Wayscriber's, a group opens while the pointer is on it or its tools, or between them on their bands; the centre, the colours,
    /// the size, another group or a tool away from its tools close it. Its tools reach past its wedge, so crossing a neighbouring tool on
    /// the way out to them keeps it open.
    /// </summary>
    private RadialHit Hover( Point2 point )
    {
        var hit = Hit( point );
        var distance = RadialMenuLayout.Distance( Center, point ) / Scale;
        var between = distance is >= RadialMenuLayout.ToolRingInnerRadius and <= RadialMenuLayout.ChildBandOuterRadius;
        var keep = _expanded is { } open &&
                   between &&
                   (hit.Part is RadialPart.Child or RadialPart.None ||
                    hit.Part == RadialPart.Tool && RadialMenuLayout.Spans( open, RadialMenuLayout.Angle( Center, point ), Slices[open].Children.Length ));

        if ( hit.Part == RadialPart.Tool && Slices[hit.Index].Opens )
        {
            _expanded = hit.Index;
        }
        else if ( !keep )
        {
            _expanded = null;
        }

        _hover = hit;

        return hit;
    }

    private Outcome Press( Point2 point )
    {
        _painted = true;
        var hit = Hover( point );

        return hit.Part switch
        {
            RadialPart.Size => BeginSize( point ),
            RadialPart.Tool when Slices[hit.Index].Opens => Outcome.Consumed,
            RadialPart.Tool => Choose( Slices[hit.Index].Command! ),
            RadialPart.Child when _expanded is { } parent => Choose( Slices[parent]
                .Children[hit.Index].Command! ),
            RadialPart.Color => PickColor( hit.Index ),
            _ => Close( )
        };
    }

    private Outcome Move( Point2 point )
    {
        if ( _size is not null )
        {
            return AdjustSize( point );
        }

        if ( _held && RadialMenuLayout.Distance( _press, point ) > RadialMenuLayout.FlickDistance )
        {
            _armed = true;
        }

        Hover( point );

        return Outcome.Consumed;
    }

    private Outcome Leave( )
    {
        _hover = new( RadialPart.None );

        return Outcome.Consumed;
    }

    /// <summary>
    /// The release of the middle press. Without travel the menu stays to click. After a flick, a release back at the start cancels;
    /// once shown, a release on a group's tool or a colour picks it; otherwise the direction alone picks a tool, or opens a group.
    /// Before the menu shows, direction is measured from the press, which an output's edge may have moved the menu away from.
    /// </summary>
    private Outcome Release( Point2 point )
    {
        _held = false;
        if ( !_armed )
        {
            _painted = true;

            return Outcome.Consumed;
        }

        var shown = Painted;
        var origin = shown ? Center : _press;

        // Unseen, the flick's own distance cancels it, as it armed it; once shown, the centre as drawn does.
        if ( RadialMenuLayout.Distance( origin, point ) <= (shown ? RadialMenuLayout.CenterRadius * Scale : RadialMenuLayout.FlickDistance) )
        {
            return Close( );
        }

        if ( shown )
        {
            var hit = Hover( point );
            if ( hit.Part == RadialPart.Child && _expanded is { } parent )
            {
                return Choose( Slices[parent]
                    .Children[hit.Index].Command! );
            }

            if ( hit.Part == RadialPart.Color )
            {
                return PickColor( hit.Index );
            }

            if ( hit.Part == RadialPart.Size )
            {
                return Outcome.Consumed;
            }
        }

        var wedge = RadialMenuLayout.ToolAt( RadialMenuLayout.Angle( origin, point ) );
        if ( Slices[wedge].Opens )
        {
            // A group never picks one of its tools blind: it opens, and the menu shows to pick from it.
            _expanded = wedge;
            _painted = true;

            return Outcome.Consumed;
        }

        return Choose( Slices[wedge].Command! );
    }

    private Outcome Choose( string command )
    {
        Close( );

        return _app.Execute( command );
    }

    private Outcome PickColor( int index )
    {
        var colors = _app.Colors;
        Close( );

        return index < colors.Length ? _app.ApplyColor( colors[index].Color ) : Outcome.Consumed;
    }

    private Outcome BeginSize( Point2 point )
    {
        _sizeSlider = _app.SizeSlider;
        if ( _sizeSlider is null )
        {
            return Outcome.Consumed;
        }

        _size = _app.BeginStyleEdit( _sizeSlider.Property );

        return AdjustSize( point );
    }

    /// <summary>While dragged, the gauge follows the pointer's direction anywhere, as the toolbar's slider follows it past its ends.</summary>
    private Outcome AdjustSize( Point2 point )
    {
        if ( _size is null || _sizeSlider is null )
        {
            return Outcome.Consumed;
        }

        var value = _sizeSlider.At( RadialMenuLayout.SizeFraction( RadialMenuLayout.Angle( Center, point ) ) );
        _size.Preview( _sizeSlider.Property, new PropertyValue.Number( value ) );

        return Outcome.Consumed;
    }

    private Outcome EndSize( bool commit )
    {
        var edit = _size;
        _size = null;
        _sizeSlider = null;
        if ( edit is null )
        {
            return Outcome.Consumed;
        }

        if ( commit )
        {
            return edit.Commit( );
        }

        edit.Cancel( );

        return Outcome.Consumed;
    }

    /// <summary>Each wheel step changes the size by its slider's step, as over the toolbar's slider; the menu stays open.</summary>
    private Outcome Wheel( Scrolled scroll )
    {
        var steps = _wheel.Take( scroll );
        if ( steps == 0 || _size is not null || _app.SizeSlider is not { } slider )
        {
            return Outcome.Consumed;
        }

        _painted = true;
        if ( slider.Property == HighlightRingStyle.Property && _app.StepHighlightRadius( steps ) is { } highlight )
        {
            return highlight;
        }

        var edit = _app.BeginStyleEdit( slider.Property );
        edit?.Preview( slider.Property, new PropertyValue.Number( Math.Clamp( slider.Value + steps * slider.WheelStep, slider.Minimum, slider.Maximum ) ) );

        return edit?.Commit( ) ?? Outcome.Consumed;
    }

    private Outcome Key( KeyEvent key )
    {
        if ( key.Key == KeyCode.Escape )
        {
            return Close( );
        }

        if ( _app.IsToggle( key ) )
        {
            _app.KeyUsed( );

            return Close( );
        }

        // Shift, Control, Alt and Super alone (keysyms 0xffe1 to 0xffee) start a chord; they keep the menu open.
        if ( ( uint ) key.Key is >= 0xffe1 and <= 0xffee )
        {
            return Outcome.Consumed;
        }

        if ( _app.HandleForwardedShortcut( key ) is { } forwarded )
        {
            return forwarded;
        }

        // Modal, the menu kept the key from the text being typed under it; once closed, the key is routed again without it. That
        // route already offered it to the shortcuts, so it goes no further.
        Close( );

        return _app
            .Route( key )
            .Combine( Outcome.Consumed );
    }

    private Outcome Close( )
    {
        EndSize( commit: false );
        _app.Close( );

        return Outcome.Consumed;
    }

    public void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        if ( !Painted )
        {
            return;
        }

        _painted = true;
        var size = _app.Size;
        if ( _veil is null || _veil.Bounds != new Rect2( 0, 0, size.Width, size.Height ) )
        {
            _veil = new( new( NodeLayer.Overlay, Id.Value, 0 ), new( 0, 0, size.Width, size.Height ), NodeSpace.Screen, new VeilVisual( 0, VeilAlpha ) );
        }

        var visual = Visual( );
        if ( _node?.Payload is not RadialMenuVisual shown || !shown.SameAs( visual ) )
        {
            // The node reaches past the size gauge for its shadow and the size under the centre.
            var reach = (RadialMenuLayout.SizeGaugeOuterRadius + 8) * visual.Scale;
            var bounds = new Rect2( visual.Center.X - reach, visual.Center.Y - reach, visual.Center.X + reach, visual.Center.Y + reach );
            _node = new( new( NodeLayer.Overlay, Id.Value, 1 ), bounds, NodeSpace.Screen, visual );
        }

        builder.Add( _veil );
        builder.Add( _node );
    }

    private RadialMenuVisual Visual( )
    {
        var active = _app.ActiveCommand;
        var tools = ImmutableArray.CreateBuilder<RadialChoiceVisual>( Slices.Length );
        for ( var index = 0; index < Slices.Length; index++ )
        {
            var slice = Slices[index];
            var holds = slice.Opens ? slice.Children.Any( child => child.Command == active ) : slice.Command == active;
            tools.Add( Choice( slice, holds, _hover == new RadialHit( RadialPart.Tool, index ) ) );
        }

        var children = ImmutableArray<RadialChoiceVisual>.Empty;
        if ( _expanded is { } parent )
        {
            // A group's tools are too narrow for their keys; help lists them.
            children =
            [
                .. Slices[parent]
                    .Children.Select( ( child, index ) =>
                        Choice( child, child.Command == active, _hover == new RadialHit( RadialPart.Child, index ), keyed: false ) )
            ];
        }

        var current = _app.Color;
        var colors = _app
            .Colors.Select( ( item, index ) =>
                new RadialSwatchVisual( item.Color, item.Recent, item.Color == current, _hover == new RadialHit( RadialPart.Color, index ) )
                { Label = item.Label } )
            .ToImmutableArray( );

        // The toolbar's slider follows the preview, so the gauge shows a drag as it goes.
        var slider = _app.SizeSlider;
        RadialSizeVisual? size =
            slider is null ? null : new( slider.Fraction( slider.Value ), slider.Readout( _app.UiText.Paint ),
                _hover.Part == RadialPart.Size, _size is not null );

        return new( Center, tools.MoveToImmutable( ), _expanded, children, colors, size,
            _app.ToolIcon, current, _hover.Part == RadialPart.Center, Scale );
    }

    private RadialChoiceVisual Choice( RadialSlice slice, bool active, bool hovered, bool keyed = true ) =>
        new( slice.Label, slice.Icon, keyed && slice.Command is { } command ? _app.Key( command ) : null, active, hovered, slice.Opens );

    public long? NextDeadline( long now ) => Painted ? null : _paintAt;
}

file static class LocalNames
{
    internal const string RadialMenu = "radial-menu";
}
