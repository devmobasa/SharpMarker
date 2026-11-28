using SharpMarker.Domain;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Text;

namespace SharpMarker.Interaction.Find;

/// <summary>A non-modal find field: the canvas still draws, and a press outside hands text input back to it.</summary>
internal sealed partial class FindTextSurface( FindContext app ) : IDodging
{
    private readonly TextEditorBuffer _editor = new( "" );

    private string _preedit = "";

    private int _preeditCaret;

    private Rect2? _candidate;

    private bool _allBoards;

    private bool _focused = true;

    private FindControl _focus;

    private FindControl? _pressed;

    private long? _due;

    private SceneId? _queryPage;

    public SurfaceId Id { get; } = new( FindNames.Surface );

    public SurfaceTraits Traits => SurfaceTraits.Context | SurfaceTraits.AcceptsKeys | (IsQueryFocused ? SurfaceTraits.AcceptsText : SurfaceTraits.None);

    public int StackOrder => FindNames.SurfaceStackOrder;

    public bool WantsKeys => true;

    public bool WantsKey( KeyEvent key ) => _focused || key.Key == KeyCode.Escape && !app.EditingText;

    internal bool HasKeyboardFocus => _focused;

    private bool IsQueryFocused => _focused && _focus == FindControl.Query;

    public TextInputSnapshot? TextInput => QueryInput( );

    private TextInputSnapshot? QueryInput( )
    {
        if ( !IsQueryFocused )
        {
            return null;
        }

        return new( _editor.Text, Field, _editor.Caret, _editor.Anchor ?? _editor.Caret ) { CandidateRect = _candidate };
    }

    public long KeyboardFocusVersion { get; private set; }

    public Vector2 Shift { get; private set; }

    public void Dodged( Vector2 shift ) => Shift = shift;

    public Rect2? Resting => Bounds;

    public IReadOnlyList<Rect2> Avoid => app.Panels.DrawnToolbarBounds is { } toolbar ? [toolbar.Inflate( FindNames.Margin )] : [];

    internal void FocusQuery( )
    {
        _focused = true;
        _focus = FindControl.Query;
        _editor.Select( 0, _editor.Text.Length );
        KeyboardFocusVersion++;
    }

    internal void ObservePointer( PointerButton button )
    {
        var shown = Bounds.Translate( Shift );
        if ( button.Pressed && !shown.Contains( button.Position ) )
        {
            _focused = false;
            _preedit = "";
            _candidate = null;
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
            case TextPreedit preedit:
                _preedit = SingleLine( preedit.Text );
                _preeditCaret = preedit.CursorEnd;
                _candidate = preedit.CandidateRect;

                return Outcome.Consumed;
            case TextCommit commit:
                _editor.ApplyCommit( commit with { Text = SingleLine( commit.Text ) }, join: false );
                _preedit = "";
                _candidate = null;

                return QueryChanged( );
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
                app.Refresh( _editor.Text, _allBoards );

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
        ClearComposition( );

        return Outcome.Consumed;
    }

    private bool ShouldRevealPendingQuery( ) => _focused && _queryPage == app.Page;

    private void ClearComposition( )
    {
        _preedit = "";
        _preeditCaret = 0;
        _candidate = null;
    }

    private static string SingleLine( string value ) => value
        .Replace( '\r', ' ' )
        .Replace( '\n', ' ' )
        .Replace( '\t', ' ' );

    private Outcome QueryChanged( )
    {
        _queryPage = app.Page;

        if ( app.IsLarge )
        {
            _due = app.Clock.After( TimeSpan.FromMilliseconds( FindNames.DebounceMs ) );

            return Outcome.Consumed;
        }

        app.Refresh( _editor.Text, _allBoards );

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
