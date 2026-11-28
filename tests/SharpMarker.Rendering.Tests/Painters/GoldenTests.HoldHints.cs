using SharpMarker.TestSupport;

namespace SharpMarker.Rendering.Tests;

public sealed partial class GoldenTests
{
    private const KeyCode ControlLeft = ( KeyCode ) 0xffe3;

    private const KeyCode ShiftLeft = ( KeyCode ) 0xffe1;

    private static void ApplyHoldHints( string name, InteractionController app, ManualTimeProvider time )
    {
        if ( name is not ("toolbar-hints" or "boards-hints") )
        {
            return;
        }

        app.Handle( new KeyEvent( time.GetTimestamp( ), ControlLeft, "", true, false, Modifiers.Ctrl ) );
        if ( name == "boards-hints" )
        {
            app.Handle( new KeyEvent( time.GetTimestamp( ), ShiftLeft, "", true, false, Modifiers.Ctrl | Modifiers.Shift ) );
        }

        time.Advance( TimeSpan.FromMilliseconds( 500 ) );
        app.Handle( new Tick( time.GetTimestamp( ) ) );
    }
}
