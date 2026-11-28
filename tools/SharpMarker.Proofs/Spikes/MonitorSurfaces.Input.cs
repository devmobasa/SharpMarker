using System.Text.Json.Nodes;
using TextInputUnstable;
using Wayland;
using Wayland.SourceGenerator;

namespace SharpMarker.Proofs.Spikes;

/// <summary>The seat's pointer, keyboard and text input, each event reported with the index of the surface it concerns.</summary>
internal sealed partial class MonitorSurfaces : WlPointer.IEvents, WlKeyboard.IEvents, ZwpTextInputV3.IEvents
{
    private const uint GetPointerOpcode = 0;

    private const uint GetKeyboardOpcode = 1;

    private const uint GetTextInputOpcode = 1;

    private WlPointer? _pointer;

    private WlKeyboard? _keyboard;

    private ZwpTextInputV3? _textInput;

    /// <summary>The surface with pointer focus; motion carries no surface, so its coordinates are relative to this one.</summary>
    private int _pointerSurface = -1;

    /// <summary>The surface with keyboard focus; key events carry no surface either.</summary>
    private int _keyboardSurface = -1;

    private void BindSeat( )
    {
        _pointer = Child( _seat!, GetPointerOpcode, WlPointer.BindFactory, [WlArgument.NewId] );
        _pointer.Events = this;
        _keyboard = Child( _seat!, GetKeyboardOpcode, WlKeyboard.BindFactory, [WlArgument.NewId] );
        _keyboard.Events = this;
        if ( _textInputs is not null )
        {
            _textInput = Child( _textInputs, GetTextInputOpcode, ZwpTextInputV3.BindFactory, [WlArgument.NewId, _seat] );
            _textInput.Events = this;
        }
    }

    private void DisposeSeat( )
    {
        _textInput?.Destroy( );
        _pointer?.DestroyProxy( );
        _keyboard?.DestroyProxy( );
        _seat?.DestroyProxy( );
    }

    private JsonObject At( int surface, WlFixed x, WlFixed y ) => new( )
    {
        [LocalNames.Surface] = surface,
        [LocalNames.X] = Math.Round( ( double ) x, 2 ),
        [LocalNames.Y] = Math.Round( ( double ) y, 2 )
    };

    void WlPointer.IEvents.OnEnter( uint serial, WlSurface surface, WlFixed surfaceX, WlFixed surfaceY )
    {
        _pointerSurface = IndexOf( surface );
        Report( LocalNames.PointerEnter, At( _pointerSurface, surfaceX, surfaceY ) );
    }

    void WlPointer.IEvents.OnLeave( uint serial, WlSurface surface ) =>
        Report( LocalNames.PointerLeave, new JsonObject { [LocalNames.Surface] = IndexOf( surface ) } );

    void WlPointer.IEvents.OnMotion( uint time, WlFixed surfaceX, WlFixed surfaceY ) =>
        Report( LocalNames.PointerMotion, At( _pointerSurface, surfaceX, surfaceY ) );

    void WlPointer.IEvents.OnButton( uint serial, uint time, uint button, WlPointer.ButtonStateEnum state ) =>
        Report( LocalNames.PointerButton, new JsonObject
        {
            [LocalNames.Surface] = _pointerSurface,
            [LocalNames.Pressed] = state == WlPointer.ButtonStateEnum.Pressed
        } );

    void WlPointer.IEvents.OnAxis( uint time, WlPointer.AxisEnum axis, WlFixed value )
    {
    }

    void WlPointer.IEvents.OnFrame( )
    {
    }

    void WlPointer.IEvents.OnAxisSource( WlPointer.AxisSourceEnum axisSource )
    {
    }

    void WlPointer.IEvents.OnAxisStop( uint time, WlPointer.AxisEnum axis )
    {
    }

    void WlPointer.IEvents.OnAxisDiscrete( WlPointer.AxisEnum axis, int discrete )
    {
    }

    void WlPointer.IEvents.OnAxisRelativeDirection( WlPointer.AxisEnum axis, WlPointer.AxisRelativeDirectionEnum direction )
    {
    }

    void WlPointer.IEvents.OnAxisValue120( WlPointer.AxisEnum axis, int value120 )
    {
    }

    void WlKeyboard.IEvents.OnKeymap( WlKeyboard.KeymapFormatEnum format, int fd, uint size ) => PosixClose( fd );

    void WlKeyboard.IEvents.OnEnter( uint serial, WlSurface surface, ReadOnlySpan<int> keys )
    {
        var held = new JsonArray( );
        foreach ( var key in keys )
        {
            held.Add( key );
        }

        _keyboardSurface = IndexOf( surface );
        Report( LocalNames.KeyboardEnter, new JsonObject { [LocalNames.Surface] = IndexOf( surface ), [LocalNames.Keys] = held } );
    }

    void WlKeyboard.IEvents.OnLeave( uint serial, WlSurface surface )
    {
        _keyboardSurface = -1;
        Report( LocalNames.KeyboardLeave, new JsonObject { [LocalNames.Surface] = IndexOf( surface ) } );
    }

    void WlKeyboard.IEvents.OnKey( uint serial, uint time, uint key, WlKeyboard.KeyStateEnum state ) =>
        Report( LocalNames.KeyboardKey, new JsonObject
        {
            [LocalNames.Surface] = _keyboardSurface,
            [LocalNames.Key] = key,
            [LocalNames.Pressed] = state == WlKeyboard.KeyStateEnum.Pressed
        } );

    void WlKeyboard.IEvents.OnModifiers( uint serial, uint modsDepressed, uint modsLatched, uint modsLocked, uint group )
    {
    }

    void WlKeyboard.IEvents.OnRepeatInfo( int rate, int delay ) =>
        Report( LocalNames.KeyboardRepeat, new JsonObject { [LocalNames.Rate] = rate, [LocalNames.Delay] = delay } );

    /// <summary>A text input is enabled wherever it enters, as an editor would, so the compositor's IME routing is visible.</summary>
    void ZwpTextInputV3.IEvents.OnEnter( WlSurface surface )
    {
        _textInput!.Enable( );
        _textInput.Commit( );
        Report( LocalNames.TextEnter, new JsonObject { [LocalNames.Surface] = IndexOf( surface ) } );
    }

    void ZwpTextInputV3.IEvents.OnLeave( WlSurface surface )
    {
        _textInput!.Disable( );
        _textInput.Commit( );
        Report( LocalNames.TextLeave, new JsonObject { [LocalNames.Surface] = IndexOf( surface ) } );
    }

    void ZwpTextInputV3.IEvents.OnPreeditString( string? text, int cursorBegin, int cursorEnd )
    {
    }

    void ZwpTextInputV3.IEvents.OnCommitString( string? text )
    {
    }

    void ZwpTextInputV3.IEvents.OnDeleteSurroundingText( uint beforeLength, uint afterLength )
    {
    }

    void ZwpTextInputV3.IEvents.OnDone( uint serial )
    {
    }

    void ZwpTextInputV3.IEvents.OnAction( ZwpTextInputV3.ActionEnum action, uint serial )
    {
    }

    void ZwpTextInputV3.IEvents.OnLanguage( string language )
    {
    }

    void ZwpTextInputV3.IEvents.OnPreeditHint( uint start, uint end, ZwpTextInputV3.PreeditHintEnum hint )
    {
    }

    [System.Runtime.InteropServices.DllImport( LocalNames.LibcSo6, EntryPoint = LocalNames.Close )]
    private static extern int PosixClose( int fd );
}

file static class LocalNames
{
    internal const string Close = "close";

    internal const string Delay = "delay";

    internal const string Key = "key";

    internal const string KeyboardEnter = "keyboard.enter";

    internal const string KeyboardKey = "keyboard.key";

    internal const string KeyboardLeave = "keyboard.leave";

    internal const string KeyboardRepeat = "keyboard.repeat";

    internal const string Keys = "keys";

    internal const string LibcSo6 = "libc.so.6";

    internal const string PointerButton = "pointer.button";

    internal const string PointerEnter = "pointer.enter";

    internal const string PointerLeave = "pointer.leave";

    internal const string PointerMotion = "pointer.motion";

    internal const string Pressed = "pressed";

    internal const string Rate = "rate";

    internal const string Surface = "surface";

    internal const string TextEnter = "text.enter";

    internal const string TextLeave = "text.leave";

    internal const string X = "x";

    internal const string Y = "y";
}
