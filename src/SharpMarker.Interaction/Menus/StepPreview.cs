namespace SharpMarker.Interaction.Menus;

/// <summary>Who scheduled a palette step's pending preview.</summary>
internal enum PreviewSource
{
    /// <summary>A key moved the focus: a font previews after a short pause, any other row at once.</summary>
    Key,

    /// <summary>The pointer moved the focus onto a row it hovers.</summary>
    Pointer,

    /// <summary>The wheel scrolled a row into focus, which previews as a hovered row does.</summary>
    Wheel
}

/// <summary>A row whose preview waits for its moment, and who scheduled it.</summary>
internal readonly record struct PendingPreview( PaletteResult Row, long Due, PreviewSource Source );

/// <summary>What happens to a palette step's preview.</summary>
internal enum StepPreviewChange
{
    /// <summary>The focus is on <see cref="StepPreviewEvent.Row"/>, or on nothing a step previews; it applies at the event's moment, or at once.</summary>
    Focused,

    /// <summary>A tick at the event's moment.</summary>
    Ticked,

    /// <summary>The pointer left the rows or the overlay.</summary>
    PointerAway,

    /// <summary>A step opened or searched on its focused row, whose thumbnail shows without applying anything.</summary>
    Held,

    /// <summary>The step closed, left or searched again: nothing stays shown or pending.</summary>
    Cleared
}

/// <summary>One change of a palette step's preview, with the row and moment it concerns; a value, so a hover allocates nothing.</summary>
internal readonly record struct StepPreviewEvent( StepPreviewChange Change, PaletteResult? Row = null, PreviewSource Source = PreviewSource.Key,
    long? At = null )
{
    internal static readonly StepPreviewEvent PointerAway = new( StepPreviewChange.PointerAway );

    internal static readonly StepPreviewEvent Cleared = new( StepPreviewChange.Cleared );

    internal static StepPreviewEvent Focused( PaletteResult? row, PreviewSource source, long? due ) => new( StepPreviewChange.Focused, row, source, due );

    internal static StepPreviewEvent Ticked( long now ) => new( StepPreviewChange.Ticked, At: now );

    internal static StepPreviewEvent Held( PaletteResult row ) => new( StepPreviewChange.Held, row );
}

/// <summary>
/// A palette step's live preview: the row shown, applied or only holding its thumbnail, and the one row whose preview is pending, with
/// its moment and source. <see cref="After"/> is its only transition. A focus on the row shown, or on nothing, ends what is pending; a
/// focus on the pending row keeps it as it was scheduled; any other focus schedules it, or shows it at once. The pointer leaving ends
/// only a preview the pointer or the wheel scheduled, so a font a key reached still applies. A change a state does not take leaves it
/// as it is.
/// </summary>
internal readonly record struct StepPreview( PaletteResult? Shown, PendingPreview? Pending )
{
    internal static readonly StepPreview None = new( null, null );

    /// <summary>The preview after <paramref name="change"/>, and the row it applies now, if any.</summary>
    internal (StepPreview Next, PaletteResult? Applied) After( StepPreviewEvent change ) => change switch
    {
        { Change: StepPreviewChange.Focused, Row: null } => (this with { Pending = null }, null),
        { Change: StepPreviewChange.Focused, Row: { } row } when row == Shown => (this with { Pending = null }, null),
        { Change: StepPreviewChange.Focused, Row: { } row } when row == Pending?.Row => (this, null),
        { Change: StepPreviewChange.Focused, Row: { } row, At: { } due } => (this with { Pending = new( row, due, change.Source ) }, null),
        { Change: StepPreviewChange.Focused, Row: { } row } => (new( row, null ), row),
        { Change: StepPreviewChange.Ticked, At: { } now } when Pending is { } pending && now >= pending.Due => (new( pending.Row, null ), pending.Row),
        { Change: StepPreviewChange.PointerAway } when IsPointerScheduled => (this with { Pending = null }, null),
        { Change: StepPreviewChange.Held, Row: { } held } => (this with { Shown = held }, null),
        { Change: StepPreviewChange.Cleared } => (None, null),
        _ => (this, null)
    };

    /// <summary>The pointer or the wheel scheduled what is pending.</summary>
    private bool IsPointerScheduled => Pending is { Source: PreviewSource.Pointer or PreviewSource.Wheel };
}
