using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Sessions;

namespace SharpMarker.Interaction.Operations;

/// <summary>The slot every asynchronous operation runs in. Its stable name exists only as <see cref="OperationSpec.Name"/>.</summary>
public enum OperationSlot
{
    Capture,
    Export,
    Review,
    ReviewDelivery,
    ReviewCut,
    Import,
    ShapeClipboard,
    BackgroundDecode,
    ObjectDecode,
    ZoomFreeze,
    RedactionFreeze,
    ColorSample,
    ColorCopy,
    ColorPaste,
    TextCopy,
    TextPaste,
    SessionFile,
    Configurator,
    About,
    TextRecognition,
    CaptureFolder,
    TrayLink,
    UpdateCheck,
    ReplayExport,
    PdfImport,
    RecordingStart,
    RecordingFinish
}

/// <summary>What a slot does when it is already running and another start arrives.</summary>
public enum BusyPolicy
{
    /// <summary>The new start is refused and the running operation continues.</summary>
    Refuse,

    /// <summary>The running operation is canceled and its late result is rejected; the new start runs.</summary>
    Replace
}

/// <summary>
/// What a running operation holds. A slot whose <see cref="OperationSpec.Needs"/> overlap a running operation's
/// <see cref="OperationSpec.Holds"/> cannot start.
/// </summary>
[Flags]
public enum OperationHold
{
    None = 0,

    /// <summary>The canvas pixels and document: capture, export, review and image import read or replace them.</summary>
    Document = 1,

    /// <summary>The overlay's foreground: a progress panel or companion window the user is waiting on.</summary>
    Overlay = 2
}

/// <summary>Whether an operation unmaps the overlay so a chooser, region selector or companion window can take input.</summary>
public enum OperationUnmap
{
    Never,

    /// <summary>Only a request that waits for the user's choice of a file, region or session.</summary>
    WhileChoosing,

    Always
}

/// <summary>One row of the operation table: the rules every caller gets from <see cref="OperationPolicy"/>.</summary>
public abstract record OperationSpec
{
    public required OperationSlot Slot { get; init; }

    /// <summary>The stable name: the id of its progress surface, its display-list owner and its log text.</summary>
    public required string Name { get; init; }

    public BusyPolicy Busy { get; init; } = BusyPolicy.Refuse;

    public OperationHold Holds { get; init; }

    public OperationHold Needs { get; init; }

    public OperationUnmap Unmaps { get; init; }

    /// <summary>The owner retires the operation after this long; null waits for the worker.</summary>
    public TimeSpan? Deadline { get; init; }

    /// <summary>A choice has no deadline until acquisition ends and processing begins. Capture keeps its deadline while a region is chosen.</summary>
    public bool UnboundedWhileChoosing { get; init; }

    /// <summary>A hide that keeps the operations which may finish hidden keeps this one, unless its cancel was requested.</summary>
    public bool FinishesHidden { get; init; }

    public SurfaceId Surface => new( Name );

    /// <summary>The payload type its workers return. The owner refuses a completion of any other type.</summary>
    public abstract Type PayloadType { get; }

    internal abstract bool Accepts( OperationCompletion completion );

    /// <summary>A failure of this slot's payload type, for a refused completion.</summary>
    internal abstract OperationCompletion Failed( string text );
}

/// <summary>A row whose slot's workers return a <typeparamref name="T"/>; requests for the slot derive from <see cref="OperationRequest{T}"/>.</summary>
public sealed record OperationSpec<T> : OperationSpec where T : notnull
{
    public override Type PayloadType => typeof( T );

    internal override bool Accepts( OperationCompletion completion ) => completion is OperationCompletion<T>;

    internal override OperationCompletion Failed( string text ) => OperationCompletion<T>.Failed( text );
}

/// <summary>The single operation metadata table, ordered by <see cref="OperationSlot"/>.</summary>
public static class OperationSpecs
{
    private const OperationHold Foreground = OperationHold.Document | OperationHold.Overlay;

    /// <summary>
    /// One row per slot. Each row declares the payload type its workers return, then groups its identity, its busy policy, what it
    /// holds and needs, and its timing. Rows that leave a value out take the default: refuse silently, hold and need nothing, never
    /// unmap and wait for the worker.
    /// </summary>
    public static ImmutableArray<OperationSpec> All { get; } =
    [
        new OperationSpec<OperationMessage>
        {
            Slot = OperationSlot.Capture,
            Name = "capture",
            Holds = Foreground,
            Needs = OperationHold.Document,
            Unmaps = OperationUnmap.WhileChoosing,
            Deadline = TimeSpan.FromSeconds( 30 )
        },
        new OperationSpec<OperationMessage>
        {
            Slot = OperationSlot.Export,
            Name = "export",
            Holds = Foreground,
            Needs = OperationHold.Document,
            Deadline = TimeSpan.FromSeconds( 30 ),
            FinishesHidden = true
        },
        new OperationSpec<ReviewImage>
        {
            Slot = OperationSlot.Review,
            Name = "review",
            Holds = Foreground,
            Needs = OperationHold.Document,
            Deadline = TimeSpan.FromSeconds( 30 )
        },
        new OperationSpec<OperationMessage> { Slot = OperationSlot.ReviewDelivery, Name = LocalNames.ReviewDelivery, Deadline = TimeSpan.FromSeconds( 30 ) },
        new OperationSpec<ReviewImage>
        {
            Slot = OperationSlot.ReviewCut,
            Name = LocalNames.ReviewCut,
            Deadline = TimeSpan.FromSeconds( LocalNames.ReviewCutTimeoutSeconds )
        },
        new OperationSpec<ImportedImage>
        {
            Slot = OperationSlot.Import,
            Name = "import",
            Holds = Foreground,
            Needs = OperationHold.Document,
            Unmaps = OperationUnmap.WhileChoosing,
            Deadline = TimeSpan.FromSeconds( 10 ),
            UnboundedWhileChoosing = true
        },
        new OperationSpec<ShapeClipboardResult>
        {
            Slot = OperationSlot.ShapeClipboard,
            Name = LocalNames.ShapeClipboard,
            Needs = OperationHold.Document,
            Unmaps = OperationUnmap.WhileChoosing,
            Deadline = TimeSpan.FromSeconds( 15 ),
            UnboundedWhileChoosing = true
        },
        new OperationSpec<BackgroundDecodeResult>
        {
            Slot = OperationSlot.BackgroundDecode,
            Name = "decode",
            Busy = BusyPolicy.Replace,
            Deadline = TimeSpan.FromSeconds( 10 )
        },
        new OperationSpec<ObjectPixelsReady> { Slot = OperationSlot.ObjectDecode, Name = LocalNames.ObjectDecode, Deadline = TimeSpan.FromSeconds( 12 ) },
        new OperationSpec<FrozenCaptured>
        {
            Slot = OperationSlot.ZoomFreeze,
            Name = "zoom",
            Busy = BusyPolicy.Replace,
            Deadline = TimeSpan.FromSeconds( 4 ),
            UnboundedWhileChoosing = true
        },
        new OperationSpec<FrozenCaptured> { Slot = OperationSlot.RedactionFreeze, Name = LocalNames.RedactionFreeze, Deadline = TimeSpan.FromSeconds( 4 ) },
        new OperationSpec<Rgba>
        {
            Slot = OperationSlot.ColorSample,
            Name = LocalNames.ColorSample,
            Deadline = TimeSpan.FromSeconds( 30 ),
            UnboundedWhileChoosing = true
        },
        new OperationSpec<OperationMessage> { Slot = OperationSlot.ColorCopy, Name = LocalNames.ColorCopy, Deadline = TimeSpan.FromSeconds( 2 ) },
        new OperationSpec<string> { Slot = OperationSlot.ColorPaste, Name = LocalNames.ColorPaste, Deadline = TimeSpan.FromSeconds( 5 ) },
        new OperationSpec<TextCopied> { Slot = OperationSlot.TextCopy, Name = LocalNames.TextCopy, Deadline = TimeSpan.FromSeconds( 5 ) },
        new OperationSpec<TextPaste> { Slot = OperationSlot.TextPaste, Name = LocalNames.TextPaste, Deadline = TimeSpan.FromSeconds( 5 ) },
        new OperationSpec<SessionFileResolved>
        {
            Slot = OperationSlot.SessionFile,
            Name = LocalNames.SessionFile,
            Holds = OperationHold.Overlay,
            Needs = OperationHold.Overlay,
            Unmaps = OperationUnmap.WhileChoosing,
            Deadline = TimeSpan.FromSeconds( 30 ),
            UnboundedWhileChoosing = true
        },
        new OperationSpec<OperationMessage>
        {
            Slot = OperationSlot.Configurator,
            Name = "configurator",
            Holds = OperationHold.Overlay,
            Needs = OperationHold.Overlay,
            Unmaps = OperationUnmap.Always
        },
        new OperationSpec<OperationMessage>
        {
            Slot = OperationSlot.About,
            Name = "about",
            Holds = OperationHold.Overlay,
            Needs = OperationHold.Overlay,
            Unmaps = OperationUnmap.Always
        },

        // Tesseract gets 30 seconds and the clipboard a few more; drawing goes on meanwhile.
        new OperationSpec<TextRecognized>
        {
            Slot = OperationSlot.TextRecognition,
            Name = LocalNames.TextRecognition,
            Deadline = TimeSpan.FromSeconds( 40 ),
            FinishesHidden = true
        },
        new OperationSpec<OperationMessage>
        {
            Slot = OperationSlot.CaptureFolder,
            Name = LocalNames.CaptureFolder,
            Deadline = TimeSpan.FromSeconds( LocalNames.CaptureFolderTimeoutSeconds )
        },

        // The desktop may ask which application opens the tray's file or page, and the person may take their time choosing.
        new OperationSpec<OperationMessage>
        {
            Slot = OperationSlot.TrayLink,
            Name = LocalNames.TrayLink,
            Holds = OperationHold.Overlay,
            Needs = OperationHold.Overlay,
            Unmaps = OperationUnmap.Always
        },
        new OperationSpec<OperationMessage> { Slot = OperationSlot.UpdateCheck, Name = LocalNames.UpdateCheck, FinishesHidden = true },
        new OperationSpec<OperationMessage>
        {
            Slot = OperationSlot.ReplayExport,
            Name = LocalNames.ReplayExport,
            Deadline = TimeSpan.FromMinutes( LocalNames.ReplayExportTimeoutMinutes ),
            FinishesHidden = true
        },
        new OperationSpec<ImportedPdf>
        {
            Slot = OperationSlot.PdfImport,
            Name = LocalNames.PdfImport,
            Holds = Foreground,
            Needs = OperationHold.Document,
            Unmaps = OperationUnmap.WhileChoosing,
            Deadline = TimeSpan.FromMinutes( LocalNames.PdfImportTimeoutMinutes ),
            UnboundedWhileChoosing = true
        },
        new OperationSpec<RecordingBegun>
        {
            Slot = OperationSlot.RecordingStart,
            Name = LocalNames.RecordingStart,
            Holds = OperationHold.Overlay,
            Needs = OperationHold.Overlay,
            Unmaps = OperationUnmap.WhileChoosing,
            Deadline = TimeSpan.FromMinutes( LocalNames.RecordingTimeoutMinutes ),
            UnboundedWhileChoosing = true
        },
        new OperationSpec<OperationMessage>
        {
            Slot = OperationSlot.RecordingFinish,
            Name = LocalNames.RecordingFinish,
            Deadline = TimeSpan.FromMinutes( LocalNames.RecordingTimeoutMinutes ),
            FinishesHidden = true
        }
    ];

    public static OperationSpec For( OperationSlot slot ) => All[( int ) slot];

    /// <summary>The slots whose running keeps <paramref name="slot"/> from starting, derived from what they hold and it needs.</summary>
    public static ImmutableArray<OperationSlot> Excludes( OperationSlot slot )
    {
        var needs = For( slot ).Needs;

        return
        [
            .. All
                .Where( other => (other.Holds & needs) != 0 )
                .Select( other => other.Slot )
        ];
    }
}

file static class LocalNames
{
    internal const string CaptureFolder = "capture-folder";

    internal const int CaptureFolderTimeoutSeconds = 15;

    internal const string ColorCopy = "color-copy";

    internal const string ColorPaste = "color-paste";

    internal const string ColorSample = "color-sample";

    internal const string ObjectDecode = "object-decode";

    internal const string RedactionFreeze = "redaction-freeze";

    internal const string ReviewDelivery = "review-delivery";

    internal const string ReviewCut = "review-cut";

    internal const int ReviewCutTimeoutSeconds = 30;

    internal const string SessionFile = "session-file";

    internal const string ShapeClipboard = "shape-clipboard";

    internal const string TextCopy = "text-copy";

    internal const string TextPaste = "text-paste";

    internal const string TextRecognition = "text-recognition";

    internal const string TrayLink = "tray-link";

    internal const string UpdateCheck = "update-check";

    internal const string ReplayExport = "replay-export";

    internal const int ReplayExportTimeoutMinutes = 15;

    internal const string PdfImport = "pdf-import";

    internal const string RecordingStart = "recording-start";

    internal const string RecordingFinish = "recording-finish";

    internal const int RecordingTimeoutMinutes = 15;

    internal const int PdfImportTimeoutMinutes = 5;
}
