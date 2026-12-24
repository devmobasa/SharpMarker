using SharpMarker.Config;
using SharpMarker.Domain;

namespace SharpMarker.TestSupport;

/// <summary>Runs the production router and owner against an independent clock and fixed text metrics, recording data effects.</summary>
internal sealed class Scenario
{
    private readonly ManualTimeProvider _time = new( );

    private Point2 _pointer = new( 300, 200 );

    private PointerButtons _held;

    public InteractionController App { get; }

    public System.Collections.Generic.List<Effect> Effects { get; } = [];

    public Session Session => App.State.Session;

    public Scene Scene => App.State.Scene;

    public string[] Surfaces => App
        .State.Surfaces.Items.Select( surface => surface.Id.Value )
        .ToArray( );

    public static Scenario Start( AppConfig? config = null, Session? session = null, Size2? size = null, UiText? uiText = null,
        TouchRuntimeOptions? touch = null, ITextLayoutEngine? textLayout = null ) =>
        new( config ?? new( ), session, size ?? new( 800, 600 ), uiText, touch, textLayout );

    /// <summary>Drawing fixtures own their canvas coordinates independently of the toolbar's size and position.</summary>
    public static Scenario StartCanvas( AppConfig? config = null, Session? session = null, Size2? size = null, UiText? uiText = null,
        TouchRuntimeOptions? touch = null )
    {
        var start = config ?? new( );

        return Start( start with { Toolbar = start.Toolbar with { Visible = false } }, session, size, uiText, touch );
    }

    /// <summary>
    /// A configuration with the toolbar's idle fade off, for a test that follows the owner loop's deadlines of something else: otherwise
    /// the toolbar asks to wake four seconds after the overlay shows, and every 16 ms while it dims.
    /// </summary>
    public static AppConfig StillToolbar( AppConfig? config = null )
    {
        var start = config ?? new( );

        return start with { Toolbar = start.Toolbar with { IdleFade = false } };
    }

    private Scenario( AppConfig config, Session? session, Size2 size, UiText? uiText, TouchRuntimeOptions? touch, ITextLayoutEngine? textLayout ) =>
        App = new( TouchTestConfig.WithOptions( config, touch ), _time, textLayout ?? new TestTextLayout( ), size, session, uiText: uiText );

    public Scenario Send( InputEvent input )
    {
        if ( input is FocusChanged { Gained: false } )
        {
            _held = PointerButtons.None;
        }

        if ( input is MouseShortcutsLost )
        {
            _held &= ~MouseSideButtons;
        }

        Effects.AddRange( App.Handle( input )
            .Effects );

        return this;
    }

    public Scenario Command( string name, object? value = null, Modifiers mods = Modifiers.None )
    {
        Effects.AddRange( App.Execute( name, value, mods, _pointer )
            .Effects );

        return this;
    }

    public Scenario Press( float x, float y, Modifiers mods = Modifiers.None, MouseButton button = MouseButton.Left )
    {
        _pointer = new( x, y );
        _held |= ( PointerButtons ) (1 << ( int ) button);

        return Send( new PointerButton( _time.GetTimestamp( ), _pointer, button, true, mods ) );
    }

    public Scenario Move( float x, float y, Modifiers mods = Modifiers.None )
    {
        _pointer = new( x, y );

        return Send( new PointerMoved( _time.GetTimestamp( ), _pointer, _held, mods ) );
    }

    public Scenario Release( Modifiers mods = Modifiers.None, MouseButton button = MouseButton.Left )
    {
        _held &= ~( PointerButtons ) (1 << ( int ) button);

        return Send( new PointerButton( _time.GetTimestamp( ), _pointer, button, false, mods ) );
    }

    public Scenario Key( string chord, bool pressed = true, string text = "", bool repeat = false )
    {
        if ( !KeyChordParser.TryParse( chord, out var parsed, out var error ) )
        {
            if ( Enum.TryParse<KeyCode>( chord, out var code ) && Enum.IsDefined( code ) )
            {
                return Send( new KeyEvent( _time.GetTimestamp( ), code, text, pressed, repeat, Modifiers.None ) );
            }

            throw new ArgumentException( error, nameof( chord ) );
        }

        return Send( new KeyEvent( _time.GetTimestamp( ), parsed.Chord.Key, text, pressed, repeat, parsed.Chord.Modifiers ) );
    }

    public Scenario Text( string text, int deleteBefore = 0 ) => Send( new TextCommit( _time.GetTimestamp( ), text, deleteBefore, 0 ) );

    public Scenario Scroll( float steps, Modifiers mods = Modifiers.None, ScrollSource source = ScrollSource.Wheel ) =>
        Send( new Scrolled( _time.GetTimestamp( ), _pointer, ScrollAxis.Vertical, steps, source, mods ) );

    /// <summary>A tick <paramref name="milliseconds"/> from now, made ahead of time, so measuring ticks counts only what handling them costs.</summary>
    public Tick TickAfter( int milliseconds ) => new( _time.GetTimestamp( ) + milliseconds * _time.TimestampFrequency / 1000 );

    /// <summary>A motion to <paramref name="point"/> with the buttons held now, made ahead of time as <see cref="TickAfter"/> makes a tick.</summary>
    public PointerMoved MotionTo( Point2 point, Modifiers mods = Modifiers.None ) => new( _time.GetTimestamp( ), point, _held, mods );

    public Scenario Advance( int milliseconds )
    {
        _time.Advance( TimeSpan.FromMilliseconds( milliseconds ) );

        return Send( new Tick( _time.GetTimestamp( ) ) );
    }

    /// <summary>
    /// Lets time pass without a tick, as the owner loop's poll does: it sends a tick only once <see cref="InteractionController.NextDelay"/>
    /// says a deadline is due.
    /// </summary>
    public Scenario Wait( int milliseconds )
    {
        _time.Advance( TimeSpan.FromMilliseconds( milliseconds ) );

        return this;
    }

    public Scenario Complete( OperationId operation, OperationCompletion result ) => Send( new Completed( _time.GetTimestamp( ), operation, result ) );

    /// <summary>Completes a request with a payload, failure or notice of the type it declares.</summary>
    public Scenario Complete<T>( OperationRequest<T> request, OperationCompletion<T> result ) where T : notnull => Complete( request.Operation, result );

    public PointerButtons HeldButtons => _held;

    public int UndoCount => Session.Histories[Scene.Id].Undo.Length;

    public string DisplayText( )
    {
        var identities = new Dictionary<string, int>( );
        var lines = new System.Collections.Generic.List<string>( );
        foreach ( var node in App
                     .Build( )
                     .SelectMany( node => node.Payload is DocumentVisual document ? document.Nodes : [node] ) )
        {
            var owner = node.Key.Shape?.Value.ToString( ) ?? node.Key.Owner;
            if ( Guid.TryParse( owner, out _ ) )
            {
                if ( !identities.TryGetValue( owner, out var index ) )
                {
                    index = identities.Count + 1;
                    identities.Add( owner, index );
                }

                owner = "object:" + index;
            }

            var kind = node.Payload is Shape shape ? App.State.Kinds.For( shape )
                    .TypeName :
                node.Payload is WidgetVisual widget ? WidgetKindText( widget.Kind ) : node.Payload.GetType( ).Name;

            var box = node.Bounds;
            var bounds = FormattableString.Invariant( $"{box.Left:0.##},{box.Top:0.##},{box.Right:0.##},{box.Bottom:0.##}" );
            var data = node.Payload switch
            {
                WidgetVisual visual => $" label={visual.Label} enabled={visual.Enabled} focus={visual.Focused} pressed={visual.Pressed}" +
                                       FormattableString.Invariant(
                                           $" hover={visual.Hovered} checked={visual.Checked} color={visual.Color?.ToHex( )} value={visual.Value}" ) +
                                       FormattableString.Invariant( $" fraction={visual.Slider?.Fraction}" ),
                Shape drawing => FormattableString.Invariant( $" stroke={drawing.Style.Stroke.ToHex( )} width={drawing.Style.Width}" ) +
                                 $" fill={drawing.Style.Fill?.ToHex( )}" +
                                 FormattableString.Invariant( $" opacity={drawing.Style.Opacity} locked={drawing.Locked}" ),
                StatusVisual status => $" text={status.Text} notice={status.Notice}",
                Backdrop backdrop => (backdrop.Color is { } color ? " color=" + color.ToHex( ) : "") + (backdrop.Picture is null ? "" : " picture"),
                _ => ""
            };

            lines.Add( $"{node.Key.Layer} {owner}/{node.Key.Local} {kind} {bounds}{data}" );
        }

        return string.Join( "\n", lines );
    }

    private static string WidgetKindText( WidgetKind kind ) => kind switch
    {
        WidgetKind.Handle => "handle",
        WidgetKind.Marquee => "marquee",
        WidgetKind.WrapHandle => "wrap-handle",
        WidgetKind.DragGrip => "Handle",
        WidgetKind.RotateHandle => "rotate-handle",
        WidgetKind.VertexHandle => "vertex-handle",
        WidgetKind.Angle => "angle",
        WidgetKind.Caret => "caret",
        _ => kind.ToString( )
    };

    private const PointerButtons MouseSideButtons = PointerButtons.Back | PointerButtons.Forward | PointerButtons.Extra1 | PointerButtons.Extra2 |
                                                    PointerButtons.Extra3 | PointerButtons.Extra4;
}
