using System.Runtime.CompilerServices;
using global::Wayland;
using global::Wayland.SourceGenerator;
using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;

namespace SharpMarker.Platform.Tests;

/// <summary>Which device owns the gesture, and what a device that goes away takes with it.</summary>
[Collection( "Native environment" )]
public sealed class SeatContactTests
{
    private const float OtherMonitor = 400;

    private const uint PointerAndKeyboard = 3;

    private const uint KeyboardOnly = 2;

    /// <summary>
    /// A press on another monitor fixes where that monitor sits for the rest of the stroke. The mouse going away while its button is held
    /// ends the stroke, and with it that place: the pointer that comes back moves on the surface it enters, at that surface's own place.
    /// </summary>
    [Fact]
    public void APointerThatComesBackAfterAHeldPressMovesAtThePlaceOfTheSurfaceItEnters( )
    {
        using var client = new TabletClient( );
        using var other = new OverlaySurface( client.Connection, null, new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );
        client.Seat.UsePlaces( surface => surface == other.Surface ? new Vector2( OtherMonitor, 0 ) : default, ( _, _ ) => true, ( _, _ ) => null );
        client.Seat.Mouse.OnEnter( 1, other.Surface, new WlFixed( 10 ), new WlFixed( 20 ) );
        client.Seat.Mouse.OnButton( 2, 0, 0x110, WlPointer.ButtonStateEnum.Pressed );

        client.Compositor.SeatCapabilities( KeyboardOnly );
        client.Roundtrip( );
        client.Compositor.SeatCapabilities( PointerAndKeyboard );
        client.Roundtrip( );
        client.Events.Clear( );
        client.Seat.Mouse.OnEnter( 3, client.Surface.Surface, new WlFixed( 30 ), new WlFixed( 40 ) );
        client.Seat.Mouse.OnMotion( 0, new WlFixed( 50 ), new WlFixed( 60 ) );
        client.Seat.Mouse.OnFrame( );

        var moved = client
            .Events.OfType<PointerMoved>( )
            .Last( );

        Assert.Equal( (new Point2( 50, 60 ), PointerButtons.None), (moved.Position, moved.Held) );
    }

    /// <summary>Two pens for the table, by identity only: a contact never calls the tool it holds, it only tells one from another.</summary>
    private static readonly SeatInput.TabletTool PenA = ( SeatInput.TabletTool ) RuntimeHelpers.GetUninitializedObject( typeof( SeatInput.TabletTool ) );

    private static readonly SeatInput.TabletTool PenB = ( SeatInput.TabletTool ) RuntimeHelpers.GetUninitializedObject( typeof( SeatInput.TabletTool ) );

    private static readonly Vector2 Pressed = new( OtherMonitor, 0 );

    private static readonly Vector2 Arriving = new( 2 * OtherMonitor, 0 );

    private static readonly Dictionary<string, SeatContact> Contacts = new( )
    {
        ["nobody"] = SeatContact.Nobody.Now,
        ["mouse"] = new SeatContact.Mouse( PointerButtons.Left, null ),
        ["mouse, two buttons, placed"] = new SeatContact.Mouse( PointerButtons.Left | PointerButtons.Right, Pressed ),
        ["finger"] = new SeatContact.Finger( 3, Pressed ),
        ["pen"] = new SeatContact.Pen( PenA )
    };

    private static readonly Dictionary<string, ContactChange> Changes = new( )
    {
        ["left pressed"] = new( ContactStep.MousePressed, PointerButtons.Left, Arriving ),
        ["right pressed"] = new( ContactStep.MousePressed, PointerButtons.Right, Arriving ),
        ["left released"] = new( ContactStep.MouseReleased, PointerButtons.Left ),
        ["middle released"] = new( ContactStep.MouseReleased, PointerButtons.Middle ),
        ["mouse lost"] = new( ContactStep.MouseLost ),
        ["finger down"] = new( ContactStep.FingerDown, Place: Arriving, Finger: 5 ),
        ["finger lifted"] = new( ContactStep.FingerLifted, Finger: 3 ),
        ["another finger lifted"] = new( ContactStep.FingerLifted, Finger: 5 ),
        ["finger canceled"] = new( ContactStep.FingerCanceled ),
        ["pen down"] = new( ContactStep.PenDown, Pen: PenA ),
        ["another pen down"] = new( ContactStep.PenDown, Pen: PenB ),
        ["pen ended"] = new( ContactStep.PenEnded, Pen: PenA ),
        ["another pen ended"] = new( ContactStep.PenEnded, Pen: PenB )
    };

    /// <summary>Where each contact moves; every change a contact does not list leaves it as it is.</summary>
    private static readonly Dictionary<string, Dictionary<string, string>> Moves = new( )
    {
        ["nobody"] = new( )
        {
            ["left pressed"] = "mouse left at 800",
            ["right pressed"] = "mouse right at 800",
            ["finger down"] = "finger 5 at 800",
            ["pen down"] = "pen a",
            ["another pen down"] = "pen b"
        },
        ["mouse"] = new( ) { ["right pressed"] = "mouse left and right", ["left released"] = "nobody", ["mouse lost"] = "nobody" },
        ["mouse, two buttons, placed"] = new( ) { ["left released"] = "mouse right at 400", ["mouse lost"] = "nobody" },
        ["finger"] = new( ) { ["finger lifted"] = "nobody", ["finger canceled"] = "nobody" },
        ["pen"] = new( ) { ["pen ended"] = "nobody" }
    };

    public static IEnumerable<object[]> Pairs( ) =>
        from contact in Contacts.Keys
        from change in Changes.Keys
        select new object[] { contact, change };

    [Theory]
    [MemberData( nameof( Pairs ) )]
    public void EveryChangeOfEveryContactLeadsWhereTheTableSays( string contact, string change )
    {
        var before = Contacts[contact];
        var expected = Moves[contact].GetValueOrDefault( change, Describe( before ) );

        Assert.Equal( expected, Describe( before.After( Changes[change] ) ) );
    }

    [Fact]
    public void TheTableNamesOnlyKnownContactsAndChanges( )
    {
        Assert.Equal( Contacts.Keys, Moves.Keys );
        Assert.All( Moves.Values.SelectMany( moves => moves.Keys ), change => Assert.Contains( change, Changes.Keys ) );
        Assert.Equal( [PointerButtons.None, PointerButtons.Left, PointerButtons.Left | PointerButtons.Right, PointerButtons.None, PointerButtons.None],
            Contacts.Values.Select( held => held.Held ) );
    }

    [Fact]
    public void CancelingAFingerAdmitsThePenWhileCancelingTouchCannotTakeAHeldMouse( )
    {
        var finger = new SeatContact.Finger( 3, Pressed );
        var canceled = finger.After( new( ContactStep.FingerCanceled ) );
        var pen = canceled.After( new( ContactStep.PenDown, Pen: PenA ) );

        Assert.Equal( new SeatContact.Pen( PenA ), pen );
        Assert.Same( pen, pen.After( new( ContactStep.FingerLifted, Finger: 3 ) ) );

        var mouse = new SeatContact.Mouse( PointerButtons.Left, Pressed );

        Assert.Same( mouse, mouse.After( new( ContactStep.FingerCanceled ) ).After( new( ContactStep.PenDown, Pen: PenA ) ) );
    }

    private static string Describe( SeatContact contact ) => contact switch
    {
        SeatContact.Nobody => "nobody",
        SeatContact.Mouse mouse => "mouse " + Named( mouse.Buttons ) + (mouse.PressPlace is { } place ? $" at {place.X}" : ""),
        SeatContact.Finger finger => $"finger {finger.Id} at {finger.Place.X}",
        SeatContact.Pen pen => pen.Tool == PenA ? "pen a" : "pen b",
        _ => throw new InvalidOperationException( contact.GetType( ).Name )
    };

    private static string Named( PointerButtons buttons )
    {
        var left = buttons.HasFlag( PointerButtons.Left );
        var right = buttons.HasFlag( PointerButtons.Right );
        if ( left && right )
        {
            return "left and right";
        }

        return left ? "left" : "right";
    }
}
