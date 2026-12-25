using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;

namespace SharpMarker.Interaction.Runtime.Core;

public readonly record struct SurfaceId( string Value );

/// <summary>
/// Router policy flags. <see cref="Context"/> marks the mutually exclusive context surfaces (menu, Properties, palette, help,
/// scene list, sessions panel and toolbar popups): at most one is open, and a secondary press outside a modal one dismisses it
/// and continues to the canvas under the pointer. Chrome consumes that press without opening another menu.
/// </summary>
[Flags]
public enum SurfaceTraits
{
    None = 0,
    Modal = 1,
    AcceptsKeys = 2,
    AcceptsText = 4,
    DismissOnOutsidePress = 8,
    HitTransparent = 16,
    HidePresentation = 32,
    Context = 64,
    Chrome = 128,

    /// <summary>The surface keeps text from its construction, so a language change cancels and closes it.</summary>
    ClosesOnLanguageChange = 256,

    /// <summary>The surface is created once with the runtime; hiding the overlay closes everything else.</summary>
    Permanent = 512,

    /// <summary>The surface stays open over a page change it or anything else makes; adopting another session still closes the boards panel.</summary>
    StaysOverPageChange = 1024,

    /// <summary>The surface serves drawing, so it neither refuses nor ends passthrough.</summary>
    ServesDrawing = 2048
}

public enum Claim
{
    None, Consume, Capture
}

public sealed record InteractionCanceled( long Timestamp, string Reason ) : InputEvent( Timestamp )
{
    internal const string OutsidePress = "Outside press";

    internal const string Retracted = "Press retracted";
}

public sealed record TextInputSnapshot( string Text, Rect2 CursorRect, int Caret = -1, int Anchor = -1 )
{
    /// <summary>The input method's candidate window, when the platform reports it, in screen coordinates.</summary>
    public Rect2? CandidateRect { get; init; }
}

public interface ISurface
{
    bool IsTransitioning => false;

    void SettleMotion( )
    {
    }

    /// <summary>A frame that shows what the surface built last was handed to the screen.</summary>
    void FrameShown( )
    {
    }

    SurfaceId Id { get; }

    SurfaceTraits Traits { get; }

    bool WantsKeys { get; }

    TextInputSnapshot? TextInput => null;

    string Cursor( Point2 point ) => "default";

    int StackOrder => 0;

    int PointerOrder => StackOrder;

    /// <summary>
    /// How far the surface is drawn and hit from where it rests, as chrome that slides aside from a stroke is. The router hands it pointer
    /// input moved back by this much, so it hit-tests where it rests, and its display nodes are drawn shifted by it.
    /// </summary>
    Vector2 Shift => default;

    /// <summary>The size of one layout pixel on the output, before the output's device scale.</summary>
    float CoordinateScale => 1;

    bool AllowsShortcuts( KeyEvent key ) => false;

    /// <summary>
    /// Takes an input first, as the router's first row: before the overlay counts it as a press or a held key, and before the pointer's
    /// capture and the surfaces see it, as a playback and the tour card's Shift+Escape do. The topmost surface that takes it has it; null
    /// lets it on. Every input asks every surface, so an answer is a cheap check that allocates nothing.
    /// </summary>
    Outcome? Guard( InputEvent input ) => null;

    /// <summary>Whether Guard would take the input, without delivering it or changing state.</summary>
    bool GuardsInput( InputEvent input ) => false;

    /// <summary>
    /// While the surface is on the stack, a shortcut runs only a command it allows, wherever the key went and also for a command run by name
    /// as a shortcut; a key none of whose commands may run is taken rather than passed on. Help and the text being typed limit them so.
    /// </summary>
    bool LimitsShortcuts => false;

    /// <summary>Whether a shortcut may run this command while the surface is open; asked only of a surface that limits shortcuts.</summary>
    bool AllowsShortcut( CommandSpecification command ) => true;

    /// <summary>Null refuses a command without a key; an unhandled outcome passes it down the stack.</summary>
    Outcome? HandleCommand( string name ) => null;

    long KeyboardFocusVersion => 0;

    bool WantsKey( KeyEvent key ) => WantsKeys;

    bool Contains( Point2 point );

    Claim ClaimPointer( Point2 point, MouseButton? button );

    /// <summary>Modifier-aware claims, for a button whose configured drag may replace its built-in click action.</summary>
    Claim ClaimPointer( Point2 point, MouseButton? button, Modifiers mods ) => ClaimPointer( point, button );

    Outcome Handle( InputEvent input );

    void Reflow( )
    {
    }

    /// <summary>The surface was pushed onto the stack, however it opened.</summary>
    void Opened( )
    {
    }

    /// <summary>The surface left the stack, however it closed: what it started or showed ends with it here.</summary>
    void Closed( )
    {
    }

    void Build( DisplayListBuilder builder, LayoutContext layout );

    long? NextDeadline( long now );
}

/// <summary>Only the router decides precedence; components describe claims, focus and modal policy.</summary>
public sealed class SurfaceStack
{
    private readonly List<ISurface> _surfaces = [];

    private readonly SurfaceItems _view;

    public SurfaceStack( )
    {
        _view = new( _surfaces );
        _pointerView = _pointerSurfaces.AsReadOnly( );
    }

    internal event Action<ISurface>? Removed;

    internal event Action<ISurface>? Added;

    public SurfaceItems Items => _view;

    internal void FrameShown( )
    {
        for ( var index = 0; index < _surfaces.Count; index++ )
        {
            _surfaces[index].FrameShown( );
        }
    }

    /// <summary>Whether a surface open has one of <paramref name="traits"/>; it allocates nothing, for checks made on every frame.</summary>
    internal bool HasSurfaceWith( SurfaceTraits traits )
    {
        for ( var index = 0; index < _surfaces.Count; index++ )
        {
            if ( (_surfaces[index].Traits & traits) != 0 )
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Whether a modal surface other than a context menu is open, such as a panel that holds the document.</summary>
    internal bool HasModalPanel( )
    {
        var surfaces = Items;
        for ( var index = 0; index < surfaces.Count; index++ )
        {
            var traits = surfaces[index].Traits;
            if ( traits.HasFlag( SurfaceTraits.Modal ) && !traits.HasFlag( SurfaceTraits.Context ) )
            {
                return true;
            }
        }

        return false;
    }

    internal IReadOnlyList<ISurface> PointerItems
    {
        get
        {
            // Entry mode temporarily raises a surface. Stable insertion preserves equal-order focus precedence.
            for ( var index = 1; index < _pointerSurfaces.Count; index++ )
            {
                var item = _pointerSurfaces[index];
                var next = index;
                while ( next > 0 && _pointerSurfaces[next - 1].PointerOrder > item.PointerOrder )
                {
                    _pointerSurfaces[next] = _pointerSurfaces[next - 1];
                    next--;
                }

                _pointerSurfaces[next] = item;
            }

            return _pointerView;
        }
    }

    private readonly List<ISurface> _pointerSurfaces = [];

    private readonly IReadOnlyList<ISurface> _pointerView;

    public long Version { get; private set; }

    /// <summary>Whether a surface of this id is on the stack; it allocates nothing, as chrome asks it on every input.</summary>
    public bool Contains( SurfaceId id )
    {
        foreach ( var surface in _surfaces )
        {
            if ( surface.Id == id )
            {
                return true;
            }
        }

        return false;
    }

    public void Push( ISurface surface )
    {
        ArgumentNullException.ThrowIfNull( surface );
        if ( Contains( surface.Id ) )
        {
            throw new ArgumentException( "Surface ids must be unique.", nameof( surface ) );
        }

        var next = _surfaces.FindIndex( item => item.StackOrder > surface.StackOrder );
        _surfaces.Insert( next < 0 ? _surfaces.Count : next, surface );
        InsertPointer( surface );
        Version++;
        Added?.Invoke( surface );
    }

    private void InsertPointer( ISurface surface )
    {
        var next = _pointerSurfaces.FindIndex( item => item.PointerOrder > surface.PointerOrder );
        _pointerSurfaces.Insert( next < 0 ? _pointerSurfaces.Count : next, surface );
    }

    /// <summary>Takes a surface off the stack; looking for one that is not there, as chrome does after every input, allocates nothing.</summary>
    public bool Remove( SurfaceId id )
    {
        var index = IndexOf( id );
        if ( index < 0 )
        {
            return false;
        }

        var removed = _surfaces[index];
        _surfaces.RemoveAt( index );
        _pointerSurfaces.Remove( removed );
        Version++;
        Removed?.Invoke( removed );

        return true;
    }

    public bool BringToTop( SurfaceId id )
    {
        var index = IndexOf( id );
        if ( index < 0 )
        {
            return false;
        }

        var surface = _surfaces[index];
        _surfaces.RemoveAt( index );
        var next = _surfaces.FindIndex( item => item.StackOrder > surface.StackOrder );
        _surfaces.Insert( next < 0 ? _surfaces.Count : next, surface );
        _pointerSurfaces.Remove( surface );
        InsertPointer( surface );
        Version++;
        Added?.Invoke( surface );

        return true;
    }

    /// <summary>Whether a surface on the stack matches; it walks the stack in place, as the checks every input, tick and frame make do.</summary>
    public bool Any( Func<ISurface, bool> match )
    {
        foreach ( var surface in _surfaces )
        {
            if ( match( surface ) )
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The lowest surface of a kind on the stack, or none; it walks the stack in place.</summary>
    public T? Find<T>( ) where T : class, ISurface
    {
        foreach ( var surface in _surfaces )
        {
            if ( surface is T found )
            {
                return found;
            }
        }

        return null;
    }

    private int IndexOf( SurfaceId id )
    {
        for ( var index = 0; index < _surfaces.Count; index++ )
        {
            if ( _surfaces[index].Id == id )
            {
                return index;
            }
        }

        return -1;
    }
}
