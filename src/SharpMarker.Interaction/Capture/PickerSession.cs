using SharpMarker.Domain;

namespace SharpMarker.Interaction.Capture;

/// <summary>
/// The region picker's session. Closed; or open for a purpose, borrowing whatever freeze shows or is on its way; or open and holding the
/// freeze it caused at 100%, which ends with it. <see cref="After"/> is its only transition: an event that does not apply in a state leaves
/// the state as it is.
/// </summary>
internal abstract record PickerSession
{
    internal static readonly PickerSession Closed = new ClosedPicker( );

    /// <summary>What the open picker is for; null when it is closed.</summary>
    internal RegionPurpose? Purpose => this is OpenPicker open ? open.For : null;

    /// <summary>The freeze the picker caused and ends with it; null when it only borrows one, or is closed.</summary>
    internal AssetId? OwnFreeze => this is HoldingPicker holding ? holding.Freeze : null;

    internal PickerSession After( PickerEvent change ) => (this, change) switch
    {
        (_, PickerEvent.Opened opened ) => new BorrowingPicker( opened.Purpose ),
        (OpenPicker open, PickerEvent.FreezeClaimed claimed ) => new HoldingPicker( open.For, claimed.Freeze ),
        (HoldingPicker holding, PickerEvent.FreezeYielded ) => new BorrowingPicker( holding.For ),
        (_, PickerEvent.Left ) => Closed,
        _ => this
    };

    private sealed record ClosedPicker : PickerSession;

    private abstract record OpenPicker( RegionPurpose For ) : PickerSession;

    private sealed record BorrowingPicker( RegionPurpose For ) : OpenPicker( For );

    private sealed record HoldingPicker( RegionPurpose For, AssetId Freeze ) : OpenPicker( For );
}

/// <summary>What happens to the region picker's session.</summary>
internal abstract record PickerEvent
{
    internal static readonly PickerEvent Yielded = new FreezeYielded( );

    internal static readonly PickerEvent Gone = new Left( );

    /// <summary>The picker opened for a purpose, borrowing the freeze that shows or comes.</summary>
    internal sealed record Opened( RegionPurpose Purpose ) : PickerEvent;

    /// <summary>A freeze arrived at 100% for the open picker while the user does not hold one: the picker caused it and ends it.</summary>
    internal sealed record FreezeClaimed( AssetId Freeze ) : PickerEvent;

    /// <summary>A blur published on the picker's freeze: the picker only borrows it now.</summary>
    internal sealed record FreezeYielded : PickerEvent;

    /// <summary>The picker left the stack, however it left.</summary>
    internal sealed record Left : PickerEvent;
}
