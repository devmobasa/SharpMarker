using SharpMarker.Domain;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Every state of the shared preview slot against every event: its holder sets and releases its preview, another owner's set is refused
/// and its release ignored, a gesture's take and a publication's revoke win whoever holds the slot. No pair throws.
/// </summary>
public sealed class PreviewSlotTests
{
    public static TheoryData<string, string, string> Transitions => new( )
    {
        { Free, SetByHolder, HeldWithNewPreview },
        { Free, SetByOther, HeldByOther },
        { Free, TakeByOther, HeldByOther },
        { Free, ReleaseByHolder, Free },
        { Free, ReleaseByOther, Free },
        { Free, Revoke, Free },
        { Held, SetByHolder, HeldWithNewPreview },
        { Held, SetByOther, Held },
        { Held, TakeByOther, HeldByOther },
        { Held, ReleaseByHolder, Free },
        { Held, ReleaseByOther, Held },
        { Held, Revoke, Free }
    };

    [Theory]
    [MemberData( nameof( Transitions ) )]
    public void EachStateAnswersEachEventAsTheTableSays( string state, string change, string expected )
    {
        var slot = new PreviewSlot( );
        if ( state == Held )
        {
            slot.Set( _holder, _held );
        }

        var accepted = Apply( slot, change );

        Assert.Equal( expected, State( slot ) );
        Assert.Equal( change != SetByOther || state == Free, accepted );
    }

    private readonly object _holder = new( );

    private readonly object _other = new( );

    private static readonly Scene Page = Scene.Create( "Page" );

    private readonly ScenePreview _held = new( Page, shape => shape );

    private readonly ScenePreview _newer = new( Page, shape => shape );

    private readonly ScenePreview _others = new( Page, shape => shape );

    private bool Apply( PreviewSlot slot, string change )
    {
        switch ( change )
        {
            case SetByHolder:
                return slot.Set( _holder, _newer );
            case SetByOther:
                return slot.Set( _other, _others );
            case TakeByOther:
                slot.Take( _other, _others );

                return true;
            case ReleaseByHolder:
                slot.Release( _holder );

                return true;
            case ReleaseByOther:
                slot.Release( _other );

                return true;
            default:
                slot.Revoke( );

                return true;
        }
    }

    /// <summary>Which preview the slot shows, and whose: the holder answers a set of its own preview, which changes nothing.</summary>
    private string State( PreviewSlot slot )
    {
        if ( slot.Current is null )
        {
            return Free;
        }

        if ( ReferenceEquals( slot.Current, _others ) )
        {
            return slot.Set( _other, _others ) ? HeldByOther : Mismatch;
        }

        var shown = ReferenceEquals( slot.Current, _held ) ? Held : HeldWithNewPreview;

        return slot.Set( _holder, slot.Current ) ? shown : Mismatch;
    }

    private const string Free = "free";

    private const string Held = "held";

    private const string HeldWithNewPreview = "held, newer preview";

    private const string HeldByOther = "held by other";

    private const string Mismatch = "preview shown is not its holder's";

    private const string SetByHolder = "set by holder";

    private const string SetByOther = "set by other";

    private const string TakeByOther = "take by other";

    private const string ReleaseByHolder = "release by holder";

    private const string ReleaseByOther = "release by other";

    private const string Revoke = "revoke";
}
