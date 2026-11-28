using System.Collections.Frozen;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.Interaction.Localization;

public abstract class OperationText
{
    /// <summary>The slots whose progress label says what they do; every other slot shows <see cref="Working"/>.</summary>
    private static readonly OperationSlot[] DescribedSlots =
    [
        OperationSlot.Capture, OperationSlot.Review, OperationSlot.Import, OperationSlot.PdfImport, OperationSlot.RecordingStart,
        OperationSlot.RecordingFinish, OperationSlot.Configurator, OperationSlot.About
    ];

    /// <summary>The slots that refuse a second start with <see cref="Finish"/>.</summary>
    private static readonly OperationSlot[] FinishFirstSlots =
    [
        OperationSlot.Capture, OperationSlot.Export, OperationSlot.Review, OperationSlot.Import, OperationSlot.SessionFile,
        OperationSlot.Configurator, OperationSlot.About, OperationSlot.CaptureFolder, OperationSlot.TrayLink
    ];

    /// <summary>The slots that refuse a second start with a message of their own; the remaining slots have no busy label.</summary>
    private static readonly OperationSlot[] OwnBusySlots = [OperationSlot.ShapeClipboard, OperationSlot.TextRecognition];

    /// <param name="transform">The language's construction-time transform, applied once to each label.</param>
    /// <param name="working">The progress label of a slot that has none of its own.</param>
    /// <param name="finish">The busy label of a slot that asks for the running operation to finish first.</param>
    /// <param name="labels">The language's progress label for each slot that has its own.</param>
    /// <param name="busyLabels">The language's busy label for each slot that has its own.</param>
    protected OperationText( Func<string, string>? transform, string working, string finish, IReadOnlyDictionary<OperationSlot, string> labels,
        IReadOnlyDictionary<OperationSlot, string> busyLabels )
    {
        transform ??= static value => value;
        Working = transform( working );
        Finish = transform( finish );
        Labels = BuildLabels( transform, labels );
        BusyLabels = BuildBusyLabels( transform, busyLabels );
    }

    internal abstract ActivityText Activity { get; }

    public string Working { get; }

    public string Finish { get; }

    public IReadOnlyDictionary<OperationSlot, string> Labels { get; }

    public IReadOnlyDictionary<OperationSlot, string?> BusyLabels { get; }

    public abstract string CaptureDelivery( bool copying, bool closing );

    private FrozenDictionary<OperationSlot, string> BuildLabels( Func<string, string> transform, IReadOnlyDictionary<OperationSlot, string> described )
    {
        var labels = Enum
            .GetValues<OperationSlot>( )
            .ToDictionary( slot => slot, _ => Working );

        foreach ( var slot in DescribedSlots )
        {
            labels[slot] = transform( described[slot] );
        }

        return labels.ToFrozenDictionary( );
    }

    private FrozenDictionary<OperationSlot, string?> BuildBusyLabels( Func<string, string> transform, IReadOnlyDictionary<OperationSlot, string> own )
    {
        var labels = Enum
            .GetValues<OperationSlot>( )
            .ToDictionary( slot => slot, _ => ( string? ) null );

        foreach ( var slot in FinishFirstSlots )
        {
            labels[slot] = Finish;
        }

        foreach ( var slot in OwnBusySlots )
        {
            labels[slot] = transform( own[slot] );
        }

        return labels.ToFrozenDictionary( );
    }
}

public sealed class EnglishOperationText : OperationText
{
    private static readonly Dictionary<OperationSlot, string> LabelCaptions = new( )
    {
        [OperationSlot.Capture] = "Acquiring screenshot…",
        [OperationSlot.Review] = "Preparing review…",
        [OperationSlot.Import] = "Loading image…",
        [OperationSlot.PdfImport] = "Opening PDF…",
        [OperationSlot.RecordingStart] = "Starting recording…",
        [OperationSlot.RecordingFinish] = "Saving recording…",
        [OperationSlot.Configurator] = "Opening Configurator…",
        [OperationSlot.About] = "Opening About…"
    };

    private static readonly Dictionary<OperationSlot, string> BusyCaptions = new( )
    {
        [OperationSlot.ShapeClipboard] = "The clipboard is still busy",
        [OperationSlot.TextRecognition] = "Text recognition is already running"
    };

    private readonly string _copying;

    private readonly string _saving;

    private readonly string _copyAndClose;

    private readonly string _saveAndClose;

    public EnglishOperationText( Func<string, string>? transform = null )
        : base( transform, "Working…", "Finish the current operation first", LabelCaptions, BusyCaptions )
    {
        transform ??= static value => value;
        Activity = new EnglishActivityText( transform );
        _copying = transform( "Copying screenshot…" );
        _saving = transform( "Saving screenshot…" );
        _copyAndClose = transform( "Copying screenshot — closes when done" );
        _saveAndClose = transform( "Saving screenshot — closes when done" );
    }

    internal override ActivityText Activity { get; }

    public override string CaptureDelivery( bool copying, bool closing )
    {
        if ( copying )
        {
            return closing ? _copyAndClose : _copying;
        }

        return closing ? _saveAndClose : _saving;
    }
}
