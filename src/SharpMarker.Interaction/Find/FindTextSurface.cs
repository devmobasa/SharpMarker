using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Text;

namespace SharpMarker.Interaction.Find;

/// <summary>A non-modal find field: the canvas still draws, and a press outside hands text input back to it.</summary>
internal sealed partial class FindTextSurface( FindContext app ) : IDodging, ITextFieldSurface
{
    private readonly SingleLineField _query = new( );

    private bool _allBoards;

    private bool _focused = true;

    private FindControl _focus;

    private FindControl? _pressed;

    private long? _due;

    private SceneId? _queryPage;

    public SurfaceId Id { get; } = new( FindNames.Surface );

    public SurfaceTraits Traits => SurfaceTraits.Context | SurfaceTraits.AcceptsKeys | SurfaceTraits.StaysOverPageChange |
                                   (IsQueryFocused ? SurfaceTraits.AcceptsText : SurfaceTraits.None) |
                                   (HasKeyboardFocus ? SurfaceTraits.ServesDrawing : SurfaceTraits.None);

    public int StackOrder => FindNames.SurfaceStackOrder;

    public bool WantsKeys => true;

    public bool WantsKey( KeyEvent key ) => _focused || key.Key == KeyCode.Escape && !app.EditingText;

    internal bool HasKeyboardFocus => _focused;

    private bool IsQueryFocused => _focused && _focus == FindControl.Query;

    public SingleLineField? TextField => IsQueryFocused ? _query : null;

    public TextInputSnapshot? TextInput => TextField?.Input( Field );

    public long KeyboardFocusVersion { get; private set; }

    public Vector2 Shift { get; private set; }

    public void Dodged( Vector2 shift ) => Shift = shift;

    public Rect2? Resting => Bounds;

    public IReadOnlyList<Rect2> Avoid => app.Panels.DrawnToolbarBounds is { } toolbar ? [toolbar.Inflate( FindNames.Margin )] : [];

    internal void FocusQuery( )
    {
        _focused = true;
        _focus = FindControl.Query;
        _query.SelectAll( );
        KeyboardFocusVersion++;
    }

    internal void ObservePointer( PointerButton button )
    {
        var shown = Bounds.Translate( Shift );
        if ( button.Pressed && !shown.Contains( button.Position ) )
        {
            _focused = false;
            _query.DropComposition( );
        }
    }

    public bool Contains( Point2 point ) => Bounds.Contains( point );

    public Claim ClaimPointer( Point2 point, MouseButton? button ) => Contains( point ) ? Claim.Capture : Claim.None;

    public Outcome Handle( InputEvent input )
    {
        if ( input is Tick frame )
        {
            app.AdvanceGlide( frame.Timestamp );
        }

        switch ( input )
        {
            case TextPreedit or TextCommit when FieldInput.Composition( input, _query.IsComposing ) is { } typed:
                _query.Apply( typed );

                return input is TextCommit ? QueryChanged( ) : Outcome.Consumed;
            case KeyEvent key:
                return key.Pressed ? Key( key ) : Outcome.Consumed;
            case PointerButton { Button: MouseButton.Left } button:
                return Pointer( button );
            case InteractionCanceled:
                return LoseInput( false );
            case FocusChanged { Gained: false } focus:
                return LoseInput( focus.Keyboard );
            case Tick tick when _due is { } due && tick.Timestamp >= due:
                _due = null;
                app.Refresh( _query.Text, _allBoards );

                return ShouldRevealPendingQuery( ) ? app.Move( 0 ) : Outcome.Consumed;
            default:
                return Outcome.Ignored;
        }
    }

    private Outcome LoseInput( bool keyboardLeft )
    {
        if ( keyboardLeft )
        {
            _focused = false;
        }

        _pressed = null;
        _query.DropComposition( );

        return Outcome.Consumed;
    }

    private bool ShouldRevealPendingQuery( ) => _focused && _queryPage == app.Page;

    private Outcome QueryChanged( )
    {
        _queryPage = app.Page;

        if ( app.IsLarge )
        {
            _due = app.Clock.After( TimeSpan.FromMilliseconds( FindNames.DebounceMs ) );

            return Outcome.Consumed;
        }

        app.Refresh( _query.Text, _allBoards );

        return app.Move( 0 );
    }

    private Outcome Close( )
    {
        app.Close( );

        return Outcome.With( new EnableTextInput( null ) );
    }

    public long? NextDeadline( long now ) => Deadlines.Earlier( _due, app.GlideDue );

    /// <summary>A board sliding to a match is motion: a capture or the eyedropper waits for it, and reduced motion ends it.</summary>
    public bool IsTransitioning => app.IsGliding;

    public void SettleMotion( ) => app.FinishGlide( );

    /// <summary>However Find leaves the stack, as when another panel replaces it, a slide under way ends where it was going.</summary>
    public void Closed( ) => app.FinishGlide( );
}
