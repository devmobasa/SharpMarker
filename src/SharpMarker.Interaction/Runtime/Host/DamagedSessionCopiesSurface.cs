using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Sessions;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>Shows the exact approved files and recovery risk. Keep is focused first; only an explicit Delete starts file work.</summary>
internal sealed class DamagedSessionCopiesSurface( SessionPanelContext app, DamagedSessionCopies copies ) : ILocalizedCommandRefusal
{
    /// <summary>The host composes surfaces; the session context only asks for the review.</summary>
    internal static Outcome Open( InteractionRuntime owner, SessionPanelContext context )
    {
        if ( context.Info.DamagedCopies.NeedsAttention )
        {
            owner.State.Surfaces.Push( new DamagedSessionCopiesSurface( context, context.Info.DamagedCopies ) );
        }

        return Outcome.Consumed;
    }

    internal static void SynchronizeNotice( InteractionRuntime owner, SessionPanelContext context )
    {
        if ( !context.Info.DamagedCopies.NeedsAttention )
        {
            owner.Decisions.Remove( DecisionKind.DamagedCopies );

            return;
        }

        owner.Decisions.Offer( CreateNotice( context ) );
    }

    internal static Decision CreateNotice( SessionPanelContext context )
    {
        var message = context.Info.DamagedCopies.ReadFailed
            ? context.UiText.SessionActions.DamagedCopiesUnverified
            : context.UiText.SessionActions.DamagedCopiesRetained;
        var condition = string.Join( "\n", context.Info.DamagedCopies.Copies.Select( copy => copy.Path ) );
        DecisionAction review = new( SurfaceNames.DamagedSessionCopies, context.UiText.Decisions.ReviewCopies, DecisionRole.Primary,
            context.ReviewDamagedCopies, Answers: false );
        return new( DecisionKind.DamagedCopies, condition, message, [review] );
    }

    private readonly ScrollAccumulator _wheel = new( );

    private int _focus;

    private int _scroll;

    private int? _pressed;

    private (Rect2 Free, string Language, bool Saving, bool Failed, ImmutableArray<string> Lines)? _laid;

    public SurfaceId Id { get; } = new( SurfaceNames.DamagedSessionCopies );

    public SurfaceTraits Traits => SurfaceTraits.Modal | SurfaceTraits.AcceptsKeys | SurfaceTraits.DismissOnOutsidePress | SurfaceTraits.Context;

    public int StackOrder => LocalNames.StackOrder;

    public bool WantsKeys => true;

    public string CommandRefusal( UiText text ) => text.Sessions.CloseManageSessionsFirst;

    private Rect2 Bounds
    {
        get
        {
            var free = app.FreeArea;
            var width = MathF.Min( LocalNames.MaximumWidth, free.Width );
            var height = MathF.Min( LocalNames.MaximumHeight, free.Height );
            var left = free.Center.X - width / 2;

            return new( left, free.Top, left + width, free.Top + height );
        }
    }

    private int Visible => VisibleLines( Bounds.Height );

    private static int VisibleLines( float height )
    {
        var available = height - LocalNames.HeaderHeight - LocalNames.ButtonHeight - 3 * LocalNames.Padding;

        return Math.Max( 0, ( int ) (available / LocalNames.LineHeight) );
    }

    private bool CanDelete => app.CanDeleteDamagedCopies( copies ) && Visible >= LocalNames.MinimumVisibleLines;

    public bool Contains( Point2 point ) => Bounds.Contains( point );

    public Claim ClaimPointer( Point2 point, MouseButton? button ) => !Contains( point ) ? Claim.None :
        button == MouseButton.Left ? Claim.Capture : Claim.Consume;

    public Outcome Handle( InputEvent input )
    {
        if ( input is InteractionCanceled || input is KeyEvent { Pressed: true, Key: KeyCode.Escape } )
        {
            app.CloseDamagedCopies( );

            return Outcome.Consumed;
        }

        if ( input is KeyEvent { Pressed: true, Repeat: false } key )
        {
            return HandleKey( key );
        }

        if ( input is Scrolled scroll )
        {
            Scroll( -_wheel.Take( scroll ) );
        }

        if ( input is PointerButton { Button: MouseButton.Left } button )
        {
            var hit = Hit( button.Position );
            if ( button.Pressed )
            {
                _pressed = hit;
                _focus = hit ?? _focus;

                return Outcome.Consumed;
            }

            var pressed = _pressed;
            _pressed = null;
            if ( hit is not null && hit == pressed )
            {
                return Activate( hit.Value );
            }
        }

        return Outcome.Consumed;
    }

    private Outcome HandleKey( KeyEvent key )
    {
        if ( key.Key is KeyCode.Enter or KeyCode.Space )
        {
            return Activate( _focus );
        }

        if ( key.Key is KeyCode.Tab or KeyCode.ArrowLeft or KeyCode.ArrowRight )
        {
            _focus = _focus == LocalNames.Keep ? LocalNames.Delete : LocalNames.Keep;
        }

        if ( key.Key is KeyCode.ArrowUp or KeyCode.PageUp )
        {
            Scroll( key.Key == KeyCode.PageUp ? -Visible : -1 );
        }
        else if ( key.Key is KeyCode.ArrowDown or KeyCode.PageDown )
        {
            Scroll( key.Key == KeyCode.PageDown ? Visible : 1 );
        }

        return Outcome.Consumed;
    }

    private void Scroll( int rows ) => _scroll = Math.Clamp( _scroll + rows, 0, Math.Max( 0, Lines( ).Length - Visible ) );

    private Outcome Activate( int choice )
    {
        if ( choice == LocalNames.Delete )
        {
            return CanDelete ? app.DeleteDamagedCopies( copies ) : Outcome.Consumed;
        }

        app.CloseDamagedCopies( );

        return Outcome.Consumed;
    }

    private Rect2 ButtonBounds( int choice )
    {
        var bounds = Bounds;
        var width = MathF.Max( 0, (bounds.Width - 3 * LocalNames.Padding) / 2 );
        var left = bounds.Left + LocalNames.Padding + choice * (width + LocalNames.Padding);
        var top = MathF.Max( bounds.Top, bounds.Bottom - LocalNames.Padding - LocalNames.ButtonHeight );

        return new( left, top, left + width, MathF.Min( bounds.Bottom, top + LocalNames.ButtonHeight ) );
    }

    private int? Hit( Point2 point )
    {
        if ( ButtonBounds( LocalNames.Keep ).Contains( point ) )
        {
            return LocalNames.Keep;
        }

        return ButtonBounds( LocalNames.Delete ).Contains( point ) ? LocalNames.Delete : null;
    }

    private ImmutableArray<string> Lines( )
    {
        var free = app.FreeArea;
        var language = app.UiText.Language;
        var failed = copies.ReadFailed || app.Info.DamagedCopies.ReadFailed;
        if ( _laid is { } laid && laid.Free == free && laid.Language == language && laid.Saving == app.SavingEnabled && laid.Failed == failed )
        {
            return laid.Lines;
        }

        var lines = ImmutableArray.CreateBuilder<string>( );
        var text = app.UiText.SessionActions;
        AddWrapped( lines, text.DamagedCopiesWarning );
        AddWrapped( lines, text.DamagedCopiesSaveFirst );
        if ( failed )
        {
            AddWrapped( lines, text.DamagedCopiesUnverified );
            AddWrapped( lines, copies.SessionPath );
        }

        foreach ( var copy in copies.Copies )
        {
            AddWrapped( lines, copy.Path );
        }

        if ( !app.SavingEnabled )
        {
            AddWrapped( lines, text.EnableSavingToDeleteCopies );
        }

        var wrapped = lines.ToImmutable( );
        _laid = (free, language, app.SavingEnabled, failed, wrapped);

        return wrapped;
    }

    private void AddWrapped( ImmutableArray<string>.Builder lines, string text )
    {
        var width = MathF.Max( 1, Bounds.Width - 2 * LocalNames.Padding );
        var wrapped = app.TextLayout.Layout( text, LocalNames.BodyFont, width, app.UiText.Language );
        foreach ( var line in wrapped.Lines )
        {
            lines.Add( line.Text );
        }
    }

    public void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        var bounds = Bounds;
        Add( builder, LocalNames.Panel, 0, bounds, WidgetKinds.Panel, "" );
        var header = new Rect2( bounds.Left + LocalNames.Padding, bounds.Top, bounds.Right - LocalNames.Padding, bounds.Top + LocalNames.HeaderHeight );
        Add( builder, LocalNames.Header, 0, header, WidgetKinds.PanelHeader, app.UiText.SessionActions.ReviewDamagedCopies );
        var lines = Lines( );
        _scroll = Math.Clamp( _scroll, 0, Math.Max( 0, lines.Length - Visible ) );
        for ( var row = 0; row < Math.Min( Visible, lines.Length - _scroll ); row++ )
        {
            var top = bounds.Top + LocalNames.HeaderHeight + LocalNames.Padding + row * LocalNames.LineHeight;
            var line = new Rect2( bounds.Left + LocalNames.Padding, top, bounds.Right - LocalNames.Padding, top + LocalNames.LineHeight );
            Add( builder, LocalNames.Line, row, line, WidgetKinds.Hint, lines[_scroll + row] );
        }

        AddButton( builder, LocalNames.Keep, app.UiText.SessionActions.KeepDamagedCopies, enabled: true );
        AddButton( builder, LocalNames.Delete, app.UiText.SessionActions.DeleteDamagedCopies, CanDelete );
        var body = new Rect2( bounds.Left, bounds.Top + LocalNames.HeaderHeight, bounds.Right, ButtonBounds( LocalNames.Keep ).Top );
        ScrollIndicator.Build( builder, Id.Value, body, _scroll, Visible, lines.Length );
    }

    private void AddButton( DisplayListBuilder builder, int choice, string label, bool enabled ) =>
        builder.Add( new( new( NodeLayer.Overlay, LocalNames.Button, choice ), ButtonBounds( choice ), NodeSpace.Screen,
            new WidgetVisual( WidgetKinds.Button, label, enabled, _focus == choice, _pressed == choice ) ) );

    private static void Add( DisplayListBuilder builder, string id, int local, Rect2 bounds, string kind, string label ) =>
        builder.Add( new( new( NodeLayer.Overlay, id, local ), bounds, NodeSpace.Screen, new WidgetVisual( kind, label ) ) );

    public long? NextDeadline( long now ) => null;

    private static class LocalNames
    {
        internal const float MaximumWidth = 680;

        internal const float MaximumHeight = 440;

        internal const float Padding = 12;

        internal const float HeaderHeight = 32;

        internal const float ButtonHeight = 32;

        internal const float LineHeight = 24;

        internal const int MinimumVisibleLines = 3;

        internal const int Keep = 0;

        internal const int Delete = 1;

        internal const int StackOrder = 40;

        internal const string Panel = "session-damaged-copies:panel";

        internal const string Header = "session-damaged-copies:header";

        internal const string Line = "session-damaged-copies:line";

        internal const string Button = "session-damaged-copies:button";

        internal static readonly TextStyle BodyFont = new( FontNames.Sans, 13 );
    }
}
