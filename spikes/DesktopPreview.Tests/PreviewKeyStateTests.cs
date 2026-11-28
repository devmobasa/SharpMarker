using System.Collections.Immutable;
using System.Reflection;
using Avalonia.Input;
using SharpMarker.Interaction;
using static SharpMarker.DesktopPreview.PreviewKeyReceiver;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class PreviewKeyStateTests
{
    [Fact]
    public void EachStateAnswersEachChangeAsTheTableSays( )
    {
        PreviewKeyState[] states = [Empty, ActiveA, ActiveAB, SuppressedA, SuppressedAB];
        var table = Transitions( );
        AssertCoversClosedType( states );
        AssertCoversClosedType( table.Select( row => row.Change ) );

        var holds = states
            .OfType<PreviewKeyState.Holding>( )
            .SelectMany( held => held.Presses.Values );

        AssertCoversClosedType( holds );

        foreach ( var (change, expected) in table )
        {
            Assert.Equal( states.Length, expected.Length );
            for ( var index = 0; index < states.Length; index++ )
            {
                AssertTransition( states[index], change, expected[index] );
            }
        }
    }

    private static void AssertCoversClosedType<T>( IEnumerable<T> samples ) where T : class
    {
        var root = typeof( T );
        var cases = root
            .GetNestedTypes( BindingFlags.Public | BindingFlags.NonPublic )
            .Where( type => type.IsSealed && type.IsSubclassOf( root ) );
        var covered = samples.Select( sample => sample.GetType( ) );

        Assert.Empty( cases.Except( covered ) );
    }

    private static void AssertTransition( PreviewKeyState state, PreviewKeyChange change, Cell expected )
    {
        var (next, delivery, handled) = PreviewKeyState.After( state, change );
        Assert.Equal( expected.Delivery, delivery );
        Assert.Equal( expected.Handled, handled );
        if ( expected.Next is not PreviewKeyState.Holding expectedHolds )
        {
            Assert.IsType<PreviewKeyState.Empty>( next );

            return;
        }

        var holds = Assert.IsType<PreviewKeyState.Holding>( next ).Presses;
        Assert.Equal( expectedHolds.Presses.Count, holds.Count );
        foreach ( var (identity, hold) in expectedHolds.Presses )
        {
            Assert.Equal( hold, holds[identity] );
        }
    }

    private static (PreviewKeyChange Change, Cell[] Expected)[] Transitions( )
    {
        var aDownAgain = ADown with { Timestamp = NextTimestamp, Symbol = "A" };
        var aRepeat = ADown with { Timestamp = NextTimestamp, Repeat = true };
        var aRelease = ADown with { Timestamp = NextTimestamp, Pressed = false };
        var aCanceled = new KeyHoldCanceled( NextTimestamp, KeyCode.A );
        var cDown = new KeyEvent( NextTimestamp, KeyCode.C, "", true, false, Modifiers.Shift );
        var changedKey = aDownAgain with { Key = KeyCode.Z };
        var changedModifiers = aDownAgain with { Mods = Modifiers.None };

        return
        [
            (new PreviewKeyChange.Pressed( C, NextTimestamp, cDown, Canvas ),
                [WithPress( Empty, C, cDown ), WithPress( ActiveA, C, cDown ), WithPress( ActiveAB, C, cDown ),
                 WithPress( SuppressedA, C, cDown ), WithPress( SuppressedAB, C, cDown )]),
            (new PreviewKeyChange.Pressed( A, NextTimestamp, aDownAgain, Canvas ),
                [WithPress( Empty, A, aDownAgain ), new( ActiveA, aRepeat ), new( ActiveAB, aRepeat ), new( SuppressedA ), new( SuppressedAB )]),
            (new PreviewKeyChange.Pressed( A, NextTimestamp, changedKey, Canvas ), CanceledHold( changedKey, aCanceled )),
            (new PreviewKeyChange.Pressed( A, NextTimestamp, changedModifiers, Canvas ), CanceledHold( changedModifiers, aCanceled )),
            (new PreviewKeyChange.Pressed( A, NextTimestamp, null, Canvas ), CanceledHold( null, aCanceled )),
            (new PreviewKeyChange.Pressed( A, NextTimestamp, aDownAgain, Controls ), CanceledHold( aDownAgain, aCanceled, Controls )),
            (new PreviewKeyChange.Released( A, NextTimestamp ),
                [Ignored( Empty ), new( Empty, aRelease ), new( ActiveB, aRelease ), new( Empty ), new( ActiveB )]),
            (new PreviewKeyChange.Released( C, NextTimestamp ),
                [Ignored( Empty ), Ignored( ActiveA ), Ignored( ActiveAB ), Ignored( SuppressedA ), Ignored( SuppressedAB )]),
            (new PreviewKeyChange.FocusCanceled( ),
                [Ignored( Empty ), Ignored( Empty ), Ignored( Empty ), Ignored( SuppressedA ), Ignored( SuppressedA )]),
            (new PreviewKeyChange.ApplicationDeactivated( ), [Ignored( Empty ), Ignored( Empty ), Ignored( Empty ), Ignored( Empty ), Ignored( Empty )])
        ];
    }

    private static Cell[] CanceledHold( KeyEvent? press, KeyHoldCanceled canceled, PreviewKeyReceiver receiver = Canvas ) =>
    [
        press is null ? Ignored( Empty ) : WithPress( Empty, A, press, receiver ),
        new( SuppressedA, canceled ),
        new( SuppressedAB, canceled ),
        new( SuppressedA ),
        new( SuppressedAB )
    ];

    private static Cell WithPress( PreviewKeyState previous, PreviewKeyIdentity key, KeyEvent press, PreviewKeyReceiver receiver = Canvas )
    {
        var holds = previous is PreviewKeyState.Holding held ? held.Presses : ImmutableDictionary<PreviewKeyIdentity, PreviewKeyHold>.Empty;

        return new( new PreviewKeyState.Holding( holds.Add( key, new PreviewKeyHold.Active( press, receiver ) ) ), press );
    }

    private static Cell Ignored( PreviewKeyState next ) => new( next, Handled: false );

    private static PreviewKeyState.Holding Held( params (PreviewKeyIdentity Key, PreviewKeyHold Hold)[] presses ) =>
        new( presses.ToImmutableDictionary( pair => pair.Key, pair => pair.Hold ) );

    private sealed record Cell( PreviewKeyState Next, InputEvent? Delivery = null, bool Handled = true );

    private const long NextTimestamp = 2;

    private static readonly PreviewKeyIdentity A = new( PhysicalKey.A, Key.None );

    private static readonly PreviewKeyIdentity B = new( PhysicalKey.B, Key.None );

    private static readonly PreviewKeyIdentity C = new( PhysicalKey.C, Key.None );

    private static readonly KeyEvent ADown = new( 0, KeyCode.A, "", true, false, Modifiers.Ctrl );

    private static readonly PreviewKeyHold.Active PressedA = new( ADown, Canvas );

    private static readonly PreviewKeyHold.Active PressedB = new( new( 1, KeyCode.B, "", true, false, Modifiers.None ), Controls );

    private static readonly PreviewKeyHold.Suppressed CanceledA = new( );

    private static readonly PreviewKeyState Empty = new PreviewKeyState.Empty( );

    private static readonly PreviewKeyState ActiveA = Held( (A, PressedA) );

    private static readonly PreviewKeyState ActiveB = Held( (B, PressedB) );

    private static readonly PreviewKeyState ActiveAB = Held( (A, PressedA), (B, PressedB) );

    private static readonly PreviewKeyState SuppressedA = Held( (A, CanceledA) );

    private static readonly PreviewKeyState SuppressedAB = Held( (A, CanceledA), (B, PressedB) );
}
