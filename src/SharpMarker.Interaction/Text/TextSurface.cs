using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using DomainTokens = global::SharpMarker.Domain;
using ProtocolNames = SharpMarker.Interaction.Names.ProtocolNames;

namespace SharpMarker.Interaction.Text;

internal sealed partial class TextSurface : ISurface
{
    private readonly ITextContext _app;

    private Shape _draft;

    private readonly Shape? _original;

    private readonly TextEditorBuffer _editor;

    private readonly Guid _generation = Guid.NewGuid( );

    private (string Id, PropertyValue Value)? _pendingStyle;

    private string _preedit = "";

    private int _preeditCaret;

    private long _blink;

    private long _typingUntil;

    private bool _caret = true;

    private float? _preferredX;

    private readonly bool _note;

    /// <summary>
    /// Set as the editor finishes. A finished editor takes no previewed or restored style and sets no property, and never writes the shared
    /// preview again, so a style edit that outlives its text cannot put a preview of the finished text back over the document.
    /// </summary>
    private bool _finished;

    /// <summary>Edits <paramref name="original"/>, or starts a draft at <paramref name="point"/>; a note colour starts a sticky note.</summary>
    public TextSurface( ITextContext app, Point2 point, Shape? original, Rgba? note = null )
    {
        _app = app;
        _original = original;
        _note = original is null && note is not null;
        _draft = original ?? NewDraft( point, note );
        _editor = new( TextKind.Content( _draft )
            .Text );

        _blink = app.Clock.After( TimeSpan.FromMilliseconds( 600 ) );
        ClampDraft( );
        Preview( );
    }

    private Shape NewDraft( Point2 point, Rgba? note )
    {
        var tools = State.Session.Tools;
        if ( note is { } background )
        {
            var card = StickyNotes.Create( tools, background );

            return card with { Placement = new( CornerAt( card, point ), 0 ) };
        }

        return new TextShape
        {
            Id = ShapeId.New( ),
            Placement = new( Origin( point, tools.Text ), 0 ),
            Style = tools.StyleFor( Tool.Text ),
            Text = "",
            TextStyle = tools.Text
        };
    }

    private Point2 PlaceAt( Point2 point ) => _note
        ? CornerAt( Snapshot, point )
        : Origin( point, TextKind.Content( Snapshot )
            .TextStyle );

    private Point2 Origin( Point2 baselinePoint, TextStyle style )
    {
        var lines = State.ShapeContext.TextLayout.Layout( "", style, null ).Lines;

        var baseline = lines.IsEmpty ? 0 : lines[0].Baseline;

        return new( baselinePoint.X, baselinePoint.Y - baseline );
    }

    /// <summary>A note's card starts at the press, like a placed object; plain text keeps its first baseline there.</summary>
    private Point2 CornerAt( Shape draft, Point2 corner )
    {
        var frame = State
            .Kinds.For( draft )
            .LocalBounds( draft, State.ShapeContext );

        return new( corner.X - frame.Left, corner.Y - frame.Top );
    }

    public SurfaceId Id { get; } = new( SurfaceNames.Text );

    public SurfaceTraits Traits => SurfaceTraits.AcceptsKeys | SurfaceTraits.AcceptsText;

    /// <summary>While text is typed, wherever the keys go, only the commands marked for text input run as shortcuts.</summary>
    public bool LimitsShortcuts => true;

    public bool AllowsShortcut( CommandSpecification command ) => command.AllowDuringTextInput &&
        (!Composing || !command.TextEditingShortcut);

    public int StackOrder => 22;

    public int PointerOrder => 1;

    public bool WantsKeys => true;

    public string Cursor( Point2 point ) => WrapBounds.Contains( point ) ? ProtocolNames.EwResize : "text";

    public bool IsExisting => _original is not null;

    private Rect2? _candidateRect;

    internal bool Composing => _preedit.Length > 0;

    internal (Style Style, TextStyle TextStyle) Controls
    {
        get
        {
            var text = TextKind.Content( Snapshot );

            return (text.Style, text.TextStyle);
        }
    }

    private ITextContext State => _app;

    private string Text => _editor.Text;

    internal bool IsEmpty => Text.Length == 0;

    internal string HistoryLabel
    {
        get
        {
            if ( IsExisting )
            {
                return "Edit text";
            }

            return _note ? "Sticky note" : "Text";
        }
    }

    public TextInputSnapshot? TextInput
    {
        get
        {
            var geometry = CaretGeometry( );
            var width = MathF.Max( 1.5f, geometry.TextStyle.Size * .06f );
            var local = new Rect2( geometry.Position.X - width / 2, geometry.Position.Y, geometry.Position.X + width / 2,
                geometry.Position.Y + geometry.Height );

            var rect = State.Viewport.ToScreen( geometry.Transform.Transform( local ) );
            var cursorWidth = Math.Clamp( rect.Width, 1, 4 );
            rect = new( rect.Center.X - cursorWidth / 2, rect.Top, rect.Center.X + cursorWidth / 2, rect.Bottom );

            return new( Text, rect, _editor.Caret, _editor.Anchor ?? _editor.Caret ) { CandidateRect = Composing ? _candidateRect : null };
        }
    }

    /// <summary>Only a picker opening asks for this envelope; regular text-input updates do no extra bounds work.</summary>
    internal Rect2 PickerLine
    {
        get
        {
            var geometry = CaretGeometry( );
            var bounds = State.Kinds.For( PaintSnapshot ).LocalBounds( PaintSnapshot, State.ShapeContext );
            var line = new Rect2( bounds.Left, geometry.Position.Y, bounds.Right, geometry.Position.Y + geometry.Height );

            return State.Viewport.ToScreen( geometry.Transform.Transform( line ) ).Union( TextInput!.CursorRect );
        }
    }

    private TextCaretGeometry CaretGeometry( )
    {
        if ( _preedit.Length > 0 )
        {
            return TextEditorLayout.CompositionCaret( PaintSnapshot, State.ShapeContext, _editor.Start, _preedit, _preeditCaret );
        }

        return TextEditorLayout.Caret( PaintSnapshot, State.ShapeContext, _editor.Caret, _editor.VisualHint?.Line, _editor.VisualHint?.Alternative );
    }

    public bool Contains( Point2 point ) => State
                                                .Viewport.ToScreen( State.Kinds.WorldBounds( PaintSnapshot, State.ShapeContext ) )
                                                .Inflate( 4 )
                                                .Contains( point ) ||
                                            WrapBounds.Contains( point );

    public Claim ClaimPointer( Point2 point, MouseButton? button ) => button != MouseButton.Left ? Claim.None :
        Contains( point ) ? Claim.Capture : Claim.Consume;

    public Outcome Handle( InputEvent input )
    {
        ForgetAutomaticBulletUnlessTyping( input );

        return input switch
        {
            TextCommit commit => Insert( commit ),
            TextPreedit preedit => Preedit( preedit ),
            TextSelectionChanged selection => SelectText( selection ),
            KeyEvent { Pressed: true } key => Key( key ),
            PointerButton { Button: MouseButton.Left } button => Pointer( button ),
            PointerMoved motion => Motion( motion ),
            InteractionCanceled => StopPointer( ),
            Tick tick => Blink( tick.Timestamp ),
            FocusChanged { Gained: false } => Preedit( new( input.Timestamp, "", 0, 0, ReplaceSelection: false ) ),
            _ => Outcome.Ignored
        };
    }

    private Outcome Insert( TextCommit commit )
    {
        ConsumeStyle( );

        if ( Composing || _editor.Selected || commit is { DeleteBefore: > 0 } or { DeleteAfter: > 0 } )
        {
            _automaticBullet = null;
        }

        var convert = ShouldConvertTypedMarker( commit );
        var revision = _editor.Revision;
        _editor.ApplyCommit( commit, join: State.Clock.Timestamp < _typingUntil );

        // A space refused at the character limit typed nothing, so the marker before it stays as it is.
        if ( convert && _editor.Revision != revision )
        {
            ConvertTypedMarker( );
        }

        _typingUntil = State.Clock.After( TimeSpan.FromSeconds( 1 ) );
        _preedit = "";
        _preferredX = null;
        _editor.VisualHint = null;
        Changed( );

        return Outcome.Consumed;
    }

    private Outcome Preedit( TextPreedit preedit )
    {
        var clearedSelection = false;
        if ( preedit is { ReplaceSelection: true, Text.Length: > 0 } && _editor.Selected )
        {
            _editor.Replace( "" );
            clearedSelection = true;
        }

        var next = TextEdit.Truncate( TextEditorBuffer.Clean( preedit.Text ), TextLimits.MaximumCharacters - Text.Length );
        if ( !clearedSelection && next == _preedit && preedit.CursorEnd == _preeditCaret && preedit.CandidateRect == _candidateRect )
        {
            return Outcome.Ignored;
        }

        _preedit = next;
        _preeditCaret = preedit.CursorEnd;
        _candidateRect = preedit.CandidateRect;
        Changed( );

        return Outcome.Consumed;
    }

    private Outcome SelectText( TextSelectionChanged selection )
    {
        _editor.Select( selection.Anchor, selection.Caret );
        _editor.VisualHint = null;
        _preferredX = null;
        _preedit = "";
        Changed( );

        return Outcome.Consumed;
    }

    private void Changed( )
    {
        if ( _preedit.Length == 0 )
        {
            _preeditCaret = 0;
        }

        ConsumeStyle( );
        _draft = State
            .Kinds.For( _draft )
            .SetProperty( _draft, new( DomainTokens.DrawingPropertyNames.Text ), new PropertyValue.Text( Text ), State.ShapeContext );

        _caret = true;
        _blink = State.Clock.After( TimeSpan.FromMilliseconds( 600 ) );
        ClampDraft( );
        Preview( );
    }

    public Outcome SetProperty( string id, PropertyValue value )
    {
        if ( _finished || !_app.ValidProperty( id, value, [_draft] ) )
        {
            return Outcome.Consumed;
        }

        ConsumeStyle( );
        _draft = State
            .Kinds.For( _draft )
            .SetProperty( _draft, new( id ), value, State.ShapeContext );

        ClampDraft( );
        Preview( );

        return Outcome.Consumed;
    }

    internal void PreviewStyle( string id, PropertyValue value )
    {
        if ( _finished )
        {
            return;
        }

        _pendingStyle = (id, value);
        Preview( );
    }

    internal void CommitStyle( ) => ConsumeStyle( );

    public Shape Snapshot => _pendingStyle is { } property
        ? Clamped( State
            .Kinds.For( _draft )
            .SetProperty( _draft, new( property.Id ), property.Value, State.ShapeContext ) )
        : _draft;

    private Shape PaintSnapshot => _preedit.Length == 0
        ? Snapshot
        : Clamped( State
            .Kinds.For( Snapshot )
            .SetProperty( Snapshot, new( DomainTokens.DrawingPropertyNames.Text ),
                new PropertyValue.Text( Text[.._editor.Start] + _preedit + Text[_editor.End..] ), State.ShapeContext ) );

    private void ConsumeStyle( )
    {
        _draft = Snapshot;
        _pendingStyle = null;
    }

    public void RestoreStyle( Shape shape )
    {
        if ( _finished )
        {
            return;
        }

        _pendingStyle = null;
        _draft = State
            .Kinds.For( shape )
            .SetProperty( shape, new( DomainTokens.DrawingPropertyNames.Text ), new PropertyValue.Text( Text ), State.ShapeContext );

        Preview( );
    }

    private void Preview( )
    {
        if ( _finished )
        {
            return;
        }

        State.SetPreview( this, IsExisting
            ? new( State.Scene, shape => shape.Id == _draft.Id ? PaintSnapshot : shape, visual: ( ) => new ReplaceVisual( PaintSnapshot ) )
            : new( State.Scene, shape => shape, ( ) => PaintSnapshot ) );
    }

    public Outcome Finish( bool keep, out bool published )
    {
        published = false;
        _finished = true;
        State.ReleasePreview( this );
        var result = FinishResult( keep );
        if ( result is null )
        {
            return Outcome.Consumed;
        }

        var intent = IsExisting ? PublicationIntent.Edit : PublicationIntent.AdmittedContent;

        return _app.Apply( result, HistoryLabel, out published, intent );
    }

    internal EditResult<Scene>? FinishResult( bool keep )
    {
        if ( !keep || Text.Length == 0 && !IsExisting )
        {
            return null;
        }

        if ( Text.Length == 0 )
        {
            return SceneEdits.Remove( State.Scene, [_draft.Id] );
        }

        return IsExisting ? SceneEdits.Replace( State.Scene, [Snapshot] ) : SceneEdits.Add( State.Scene, [Snapshot] );
    }

    private Outcome Blink( long now )
    {
        if ( now >= _blink )
        {
            _caret = !_caret;
            _blink = State.Clock.After( TimeSpan.FromMilliseconds( 600 ) );
        }

        return Outcome.Ignored;
    }

    public long? NextDeadline( long now ) => _blink;
}
