using SharpMarker.Config;

namespace SharpMarker.Interaction.Commands;

/// <summary>What Presenter mode may turn on for as long as it lasts.</summary>
internal enum PresenterResource
{
    Clicks, Hud, Laser
}

/// <summary>Who has a resource Presenter mode may turn on: nobody yet, Presenter mode, which turns it off again, or the user's own choice.</summary>
internal enum Ownership
{
    Untouched, Presenter, Chosen
}

/// <summary>What happens to a resource Presenter mode may turn on.</summary>
internal enum OwnershipEvent
{
    /// <summary>Presenter mode turned it on, and turns it off again when it ends.</summary>
    TurnedOn,

    /// <summary>Presenter mode turned it off again, or a remembered preference that turns it on took it over; a hand choice stays.</summary>
    Released,

    /// <summary>It was turned off or on by hand, which a reload and Presenter mode's end leave as chosen.</summary>
    Chosen
}

/// <summary>
/// Presenter mode's temporary choices: who has its click highlights, its input HUD and its Laser, and the tool behaviour last applied on
/// entry or reload. Its transitions are <see cref="After(PresenterResource, OwnershipEvent)"/>, <see cref="After(PresenterToolBehavior)"/>
/// and <see cref="Reset"/>, which leaving or entering Presenter mode takes to start a <see cref="Fresh"/> session.
/// </summary>
internal sealed record PresenterSession( Ownership Clicks, Ownership Hud, Ownership Laser, PresenterToolBehavior? Applied )
{
    internal static readonly PresenterSession Fresh = new( Ownership.Untouched, Ownership.Untouched, Ownership.Untouched, null );

    internal Ownership Of( PresenterResource resource ) => resource switch
    {
        PresenterResource.Clicks => Clicks,
        PresenterResource.Hud => Hud,
        _ => Laser
    };

    /// <summary>The session after <paramref name="change"/> to <paramref name="resource"/>; an unchanged one is this one.</summary>
    internal PresenterSession After( PresenterResource resource, OwnershipEvent change )
    {
        var next = After( Of( resource ), change );
        if ( next == Of( resource ) )
        {
            return this;
        }

        return resource switch
        {
            PresenterResource.Clicks => this with { Clicks = next },
            PresenterResource.Hud => this with { Hud = next },
            _ => this with { Laser = next }
        };
    }

    /// <summary>The tool behaviour applied on entry or a reload, including one left to a hand choice.</summary>
    internal PresenterSession After( PresenterToolBehavior applied ) => applied == Applied ? this : this with { Applied = applied };

    /// <summary>Presenter mode starts or ends: nothing is turned on or chosen any more, and no behaviour is applied.</summary>
    internal PresenterSession Reset( ) => Fresh;

    /// <summary>The only transition of one resource's ownership.</summary>
    internal static Ownership After( Ownership owner, OwnershipEvent change ) => (owner, change) switch
    {
        (_, OwnershipEvent.TurnedOn ) => Ownership.Presenter,
        (_, OwnershipEvent.Chosen ) => Ownership.Chosen,
        (Ownership.Presenter, OwnershipEvent.Released ) => Ownership.Untouched,
        _ => owner
    };
}
