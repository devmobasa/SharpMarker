using System.Text;
using global::Wayland;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using TextInputUnstable;

namespace SharpMarker.Platform.Wayland;

/// <summary>Owns protocol batches and byte offsets; editor offsets are UTF-16 code points.</summary>
internal sealed class ImeInput : IDisposable, ZwpTextInputV3.IEvents
{
    private readonly ZwpTextInputV3 _input;

    private WlSurface _surface;

    private readonly Action<InputEvent> _dispatch;

    private readonly TimeProvider _time;

    private bool _entered;

    private Rect2? _rect;

    private string _surrounding = "";

    private int _caret;

    private int _anchor;

    private string? _preedit;

    private string? _commit;

    private int _begin;

    private int _end;

    private uint _before;

    private uint _after;

    private uint _serial;

    private bool _applying;

    private long _revision;

    internal ImeInput( ZwpTextInputV3 input, WlSurface surface, Action<InputEvent> dispatch, TimeProvider time )
    {
        _input = input;
        _surface = surface;
        _dispatch = dispatch;
        _time = time;
        input.Events = this;
    }

    internal bool Enabled { get; private set; }

    internal bool Composing { get; private set; }

    internal void Configure( Rect2? rect, string surrounding = "", bool force = false, int caret = -1, int anchor = -1 )
    {
        caret = Math.Clamp( caret < 0 ? surrounding.Length : caret, 0, surrounding.Length );
        anchor = Math.Clamp( anchor < 0 ? caret : anchor, 0, surrounding.Length );
        if ( !force && _rect == rect && _surrounding == surrounding && _caret == caret && _anchor == anchor )
        {
            return;
        }

        _rect = rect;
        _surrounding = surrounding;
        _caret = caret;
        _anchor = anchor;
        _revision++;
        if ( _entered && !_applying )
        {
            SendState( false );
        }
    }

    private void SendState( bool fromIme )
    {
        if ( _rect is { } cursor )
        {
            if ( !Enabled )
            {
                _input.Enable( );
            }

            Enabled = true;
            var window = SurroundingTextWindow.Create( _surrounding, _caret, _anchor );
            _input.SetContentType( ZwpTextInputV3.ContentHintEnum.None, ZwpTextInputV3.ContentPurposeEnum.Normal );
            _input.SetTextChangeCause( fromIme ? ZwpTextInputV3.ChangeCauseEnum.InputMethod : ZwpTextInputV3.ChangeCauseEnum.Other );
            _input.SetSurroundingText( window.Text, window.CaretBytes, window.AnchorBytes );
            _input.SetCursorRectangle( ( int ) cursor.Left, ( int ) cursor.Top, Math.Clamp( ( int ) MathF.Ceiling( cursor.Width ), 1, 4 ),
                Math.Max( 1, ( int ) MathF.Ceiling( cursor.Height ) ) );
        }
        else
        {
            if ( Enabled )
            {
                _input.Disable( );
            }

            Enabled = false;
            Composing = false;
            Reset( );
        }

        _input.Commit( );
        _serial++;
    }

    /// <summary>Text input moves to another of the overlay's surfaces: the old one is left, and the new one's enter follows its keyboard.</summary>
    internal void Retarget( WlSurface surface )
    {
        if ( surface == _surface )
        {
            return;
        }

        if ( _entered )
        {
            OnLeave( _surface );
        }

        _surface = surface;
    }

    public void OnEnter( WlSurface surface )
    {
        _entered = surface == _surface;
        if ( _entered )
        {
            SendState( false );
        }
    }

    public void OnLeave( WlSurface surface )
    {
        if ( surface == _surface )
        {
            _entered = false;
            Enabled = false;
            Composing = false;
            Reset( );
            _dispatch( new TextPreedit( _time.GetTimestamp( ), "", 0, 0, ReplaceSelection: false ) );
        }
    }

    public void OnPreeditString( string? text, int begin, int end )
    {
        _preedit = text ?? "";
        _begin = begin;
        _end = end;
    }

    public void OnCommitString( string? text ) => _commit = text;

    public void OnDeleteSurroundingText( uint before, uint after )
    {
        _before = before;
        _after = after;
    }

    public void OnDone( uint serial )
    {
        var fresh = serial == _serial;
        var commit = _commit;
        var preedit = _preedit ?? "";
        var start = Math.Min( _caret, _anchor );
        var end = Math.Max( _caret, _anchor );
        var before = SurroundingTextWindow.DeleteBefore( _surrounding, start, _before );
        var after = SurroundingTextWindow.DeleteAfter( _surrounding, end, _after );
        var begin = Utf16Offset( preedit, _begin );
        var finish = Utf16Offset( preedit, _end );
        Reset( );
        if ( !Enabled )
        {
            return;
        }

        var timestamp = _time.GetTimestamp( );
        var revision = _revision;
        var old = _surrounding;
        Composing = preedit.Length > 0;
        _applying = true;
        try
        {
            if ( commit is not null || before > 0 || after > 0 )
            {
                _dispatch( new TextCommit( timestamp, commit ?? "", before, after, ReplaceSelection: commit is not null ) );
            }

            _dispatch( new TextPreedit( timestamp, preedit, begin, finish, ReplaceSelection: preedit.Length > 0 ) );
            if ( revision == _revision )
            {
                var selection = commit is null && preedit.Length == 0 ? old[start..end] : commit ?? "";
                _surrounding = old[..(start - before)] + selection + old[(end + after)..];
                if ( commit is null && preedit.Length == 0 )
                {
                    _caret -= before;
                    _anchor -= before;
                }
                else
                {
                    _caret = start - before + selection.Length;
                    _anchor = _caret;
                }
            }
        }
        finally
        {
            _applying = false;
        }

        if ( fresh )
        {
            SendState( true );
        }
    }

    private static int Utf16Offset( string text, int bytes )
    {
        if ( bytes < 0 )
        {
            return -1;
        }

        var count = 0;
        var consumed = 0;
        foreach ( var rune in text.EnumerateRunes( ) )
        {
            if ( consumed + rune.Utf8SequenceLength > bytes )
            {
                break;
            }

            count += rune.Utf16SequenceLength;
            consumed += rune.Utf8SequenceLength;
        }

        return count;
    }

    private void Reset( )
    {
        _preedit = _commit = null;
        _before = _after = 0;
        _begin = _end = 0;
    }

    public void OnAction( ZwpTextInputV3.ActionEnum action, uint serial )
    {
    }

    public void OnLanguage( string language )
    {
    }

    public void OnPreeditHint( uint start, uint end, ZwpTextInputV3.PreeditHintEnum hint )
    {
    }

    public void Dispose( ) => _input.Destroy( );
}
