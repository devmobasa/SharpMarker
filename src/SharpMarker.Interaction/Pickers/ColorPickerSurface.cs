using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Pickers;

/// <summary>
/// The colour picker: an OKLCH hue by chroma wheel cut to what sRGB shows at the current lightness, Lightness, Chroma, Hue and Opacity
/// sliders, the old and new colours, a hex field, copy, paste, the eyedropper, recent colours and the palette, then Revert and Done. Every
/// change previews at once. For the pen's or the text's colour it says when the colour is hard to see on the page's board, with Make
/// readable beside it.
/// </summary>
internal sealed partial class ColorPickerSurface : ILocalizedCommandRefusal
{
    private static readonly Size2 PreferredSize = new( 300, PickerRegions.Height );

    /// <summary>Copy, Paste and Pick; with Default, a fourth action follows them.</summary>
    private const int PlainActionCount = 3;

    private const int DefaultActionCount = 4;

    private const int DefaultAction = 3;

    /// <summary>What the picker starts: copying and pasting a colour and sampling one; whatever closes the picker stops them.</summary>
    private static readonly ImmutableArray<OperationSlot> Slots = [OperationSlot.ColorCopy, OperationSlot.ColorPaste, OperationSlot.ColorSample];

    /// <summary>The longest hex the field takes: "#" and eight digits, alpha included.</summary>
    private const int HexLength = 9;

    private readonly PickerContext _app;

    private readonly ColorEdit _edit;

    private readonly Rgba _old;

    private Rgba _color;

    /// <summary>
    /// The shade asked for. Its chroma may be more than sRGB shows at its lightness and hue, after the lightness or hue moved; the colour
    /// shown gives up only what it must, and moving back returns to it. A grey keeps the hue it had.
    /// </summary>
    private Oklch _shade;

    private string _hex;

    private PickerDrag _drag;

    private bool _replaceHex = true;

    private bool _closed;

    private readonly Rect2? _anchor;

    private readonly Rect2? _candidates;

    private readonly Rect2? _editedLine;

    private PickerPosition Placement => PickerPlacement.Place(
        SurfaceCoordinates.Scale( _app.FreeArea, 1 / CoordinateScale ), PreferredSize,
        _anchor is { } anchor ? SurfaceCoordinates.Scale( anchor, 1 / CoordinateScale ) : null,
        _candidates is { } candidates ? SurfaceCoordinates.Scale( candidates, 1 / CoordinateScale ) : null,
        _editedLine is { } line ? SurfaceCoordinates.Scale( line, 1 / CoordinateScale ) : null );

    private Rect2 Bounds => Placement.Bounds;

    private PickerRegions Regions => new( Bounds, Placement.Upward );

    public ColorPickerSurface( PickerContext app, ColorEdit edit, Rgba color, Rect2? anchor = null )
    {
        _app = app;
        _anchor = app.Anchor( anchor );
        _candidates = app.Candidates;
        _editedLine = app.EditedLine;
        _edit = edit;
        _old = color;
        _color = color;
        _shade = Oklch.FromRgba( color );
        _hex = color.ToHex( );
    }

    public SurfaceId Id { get; } = new( SurfaceNames.Picker );

    /// <summary>However the picker closes, what it started stops with it, so a late paste or sample never reaches the next picker.</summary>
    public void Closed( )
    {
        foreach ( var slot in Slots )
        {
            _app.Drop( slot );
        }

        _app.Close( new( SurfaceNames.Eyedropper ) );
    }

    private int ActionCount => _edit.Default is null ? PlainActionCount : DefaultActionCount;

    public SurfaceTraits Traits => SurfaceTraits.Modal | SurfaceTraits.AcceptsKeys | SurfaceTraits.AcceptsText | SurfaceTraits.DismissOnOutsidePress |
                                   SurfaceTraits.ClosesOnLanguageChange;

    public int StackOrder => 40;

    public bool WantsKeys => true;

    public string CommandRefusal( UiText text ) => text.Picker.CloseTheColorPickerFirst;

    public float CoordinateScale
    {
        get
        {
            var free = _app.FreeArea;

            return SurfaceCoordinates.FitGrowth( _app.ToolbarScale, new( free.Width, free.Height ), PreferredSize );
        }
    }

    public TextInputSnapshot? TextInput => new( _hex, Regions.Hex );

    public bool Contains( Point2 point ) => Bounds.Contains( point );

    public Claim ClaimPointer( Point2 point, MouseButton? button )
    {
        if ( button is null )
        {
            return Claim.Consume;
        }

        return Contains( point ) ? Claim.Capture : Claim.None;
    }

    public Outcome Handle( InputEvent input ) => input switch
    {
        FocusChanged { Gained: false } => Close( false ),
        InteractionCanceled cancel => Close( cancel.Reason == TokenNames.OutsidePress ),
        KeyEvent { Pressed: true } key => Key( key ),
        TextCommit commit => Hex( commit ),
        PointerButton button => Button( button ),
        PointerMoved motion when _drag != PickerDrag.None => Adjust( motion.Position ),
        _ => Outcome.Consumed
    };

    private Outcome Key( KeyEvent key )
    {
        if ( key.Key is KeyCode.Escape or KeyCode.Enter )
        {
            return Close( key.Key == KeyCode.Enter );
        }

        if ( key.Mods.HasFlag( Modifiers.Ctrl ) && key.Key == KeyCode.A )
        {
            _replaceHex = true;

            return Outcome.Consumed;
        }

        if ( key.Mods.HasFlag( Modifiers.Ctrl ) && key.Key == KeyCode.C )
        {
            return _app.WriteClipboard( _color.ToHex( ) );
        }

        if ( key.Mods.HasFlag( Modifiers.Ctrl ) && key.Key == KeyCode.V )
        {
            return _app.ReadClipboard( );
        }

        if ( key.Key == KeyCode.Backspace )
        {
            return Hex( new( key.Timestamp, "", 1, 0 ) );
        }

        if ( IsTyped( key ) )
        {
            return Hex( new( key.Timestamp, key.Text, 0, 0 ) );
        }

        return Outcome.Consumed;
    }

    private static bool IsTyped( KeyEvent key ) => key.Mods is Modifiers.None or Modifiers.Shift && key.Text.Length > 0;

    private Outcome Hex( TextCommit commit )
    {
        if ( _replaceHex )
        {
            _hex = "";
            _replaceHex = false;
        }

        _hex = _hex[..Math.Max( 0, _hex.Length - Math.Max( 0, commit.DeleteBefore ) )] + commit.Text;
        if ( _hex.Length > HexLength )
        {
            _hex = _hex[..HexLength];
        }

        if ( Rgba.TryParseHex( _hex, out var color ) )
        {
            _color = color;
            _shade = Oklch.FromRgba( color, _shade.Hue );
            _edit.Preview( color );
        }

        return Outcome.Consumed;
    }

    /// <summary>A whole colour from outside the wheel, such as a swatch, the old colour, a paste or the eyedropper; a grey keeps the hue.</summary>
    internal Outcome SetColor( Rgba color )
    {
        _shade = Oklch.FromRgba( color, _shade.Hue );

        return Preview( color );
    }

    /// <summary>Asks for a shade and previews what sRGB shows of it, keeping the alpha.</summary>
    private Outcome Pick( Oklch shade )
    {
        _shade = shade;

        return Preview( shade.ToRgba( _color.A ) );
    }

    private Outcome Preview( Rgba color )
    {
        _color = color;
        _hex = color.ToHex( );
        _edit.Preview( color );

        return Outcome.Consumed;
    }

    /// <summary>Ink hard to see on the board takes the lightness that reads there; its hue and the chroma asked for stay.</summary>
    private Outcome MakeReadable( )
    {
        if ( _app.InkBoard is not { } board )
        {
            return Outcome.Consumed;
        }

        return Pick( InkContrast.Readable( _shade, board ) );
    }

    /// <summary>
    /// Keeps or reverts once. Removing the picker while it holds the pointer, as a click on Done does, cancels it again, and that second
    /// close must not undo the first.
    /// </summary>
    private Outcome Close( bool keep )
    {
        if ( _closed )
        {
            return Outcome.Consumed;
        }

        _closed = true;
        var result = Outcome.Consumed;
        if ( keep )
        {
            result = _edit.Commit( );
            _app.RememberColor( _color );
        }
        else
        {
            _edit.Cancel( );
        }

        foreach ( var slot in Slots )
        {
            result = result.Combine( _app.Cancel( slot ) );
        }

        _app.Close( new( SurfaceNames.Eyedropper ) );
        _app.Close( Id );

        return result.Combine( Outcome.With( new EnableTextInput( null ) ) );
    }

    public long? NextDeadline( long now ) => null;
}
