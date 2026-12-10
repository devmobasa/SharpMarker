using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Operations;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Runtime.Core;

public abstract record Effect;

public sealed record DismissRecoveries : Effect;

public sealed record SaveSession( Session Snapshot ) : Effect;

/// <summary>Where the first-run tour stands and how many tips were shown, to keep in the state directory.</summary>
public sealed record SetupBackgroundMode : Effect;

public sealed record SaveOnboarding( SharpMarker.Config.OnboardingDocument Document ) : Effect;

/// <param name="AlsoSave">With <paramref name="Clipboard"/>, the image is also saved as a file.</param>
public sealed record ExportCanvas( OperationId Operation, Session Snapshot, SceneId Scene, bool Annotated, bool Clipboard, bool AlsoSave = false )
    : OperationRequest<OperationMessage>( Operation );

/// <summary>A scene to save as a PDF page, with the view it shows: the screen's size and, for a board, where it has been moved to.</summary>
public sealed record PdfScene( SceneId Scene, Viewport View );

/// <summary>Every board page, its PDF view and its M2 text captured on the owner thread, saved as one Markdown folder.</summary>
public sealed record SaveBoardMarkdown( OperationId Operation, Session Snapshot, ImmutableArray<PdfScene> Pages, ImmutableArray<string> PageText, string Name )
    : OperationRequest<OperationMessage>( Operation )
{
    /// <summary>The page-label catalogue format in the interface language at the time export starts.</summary>
    public required string PageLabelFormat { get; init; }
}

/// <summary>
/// Pages saved as a PDF of a page each, titled and named after <paramref name="Name"/>: "Whiteboard - Page 2" for a page, the board's name for
/// a board, the session's for every board. <paramref name="Board"/> and <paramref name="Page"/> are what {board} and {page} name: the
/// board's and page's names, or "all boards" and "all pages".
/// </summary>
public sealed record SavePdf( OperationId Operation, Session Snapshot, ImmutableArray<PdfScene> Pages, string Name, string Board, string Page )
    : OperationRequest<OperationMessage>( Operation );

/// <summary>
/// Pages saved as an SVG file each, named after <paramref name="Name"/>: as it is for one page, and with the file's number after it for a board, when
/// <paramref name="NumberFiles"/> says so. <paramref name="Board"/> is what {board} names, and {page} names each file's own page.
/// </summary>
public sealed record SaveSvg( OperationId Operation, Session Snapshot, ImmutableArray<PdfScene> Pages, string Name, string Board, bool NumberFiles )
    : OperationRequest<OperationMessage>( Operation );

/// <summary>
/// A page's replay saved as a video, named by <c>capture.pdfFilenameTemplate</c> as a PDF of the page is. <paramref name="Frames"/> are ready for a file: see
/// <see cref="ReplayFrames.ForFile"/>. <paramref name="StepMilliseconds"/> has one step for each frame but the last.
/// </summary>
public sealed record SaveReplay( OperationId Operation, Session Snapshot, SceneId Page, ImmutableArray<Scene> Frames, Viewport View, ReplayFormat Format,
    ImmutableArray<int> StepMilliseconds, ReplayFileOptions Options, string Name, string Board, string PageName )
    : OperationRequest<OperationMessage>( Operation )
{
    /// <summary>The frames a cut follows: the file jumps from them, rather than growing everything that was cut out.</summary>
    public ImmutableArray<int> Jumps { get; init; } = [];

    /// <summary>The view of each page in the frames, which can differ across a board. A page not listed shows in <paramref name="View"/>.</summary>
    public ImmutableDictionary<SceneId, Viewport> PageViews { get; init; } = ImmutableDictionary<SceneId, Viewport>.Empty;

    /// <summary>Also put the saved file on the clipboard, unless something else is copied while it is being made.</summary>
    public bool Copy { get; init; }
}

/// <summary>What the settings ask of a saved replay besides its frames and pace.</summary>
public sealed record ReplayFileOptions(
    int HoldFirstSeconds, int HoldLastSeconds, ReplaySize Size, ReplayLivePage LivePage, bool AnimateStrokes = false,
    ReplayPageTransition Transition = ReplayPageTransition.HardCut );

/// <summary>
/// A screenshot of the full output, the active window or a region. A region the picker chose carries <see cref="Region"/>, in the frozen
/// desktop's own coordinates, and the <see cref="Frozen"/> desktop to crop it from; one without them is chosen in the portal.
/// </summary>
public sealed record CaptureScreen( OperationId Operation, string Area, string Sink ) : OperationRequest<OperationMessage>( Operation )
{
    public bool ProblemReport { get; init; }

    public Rect2? Region { get; init; }

    public AssetId? Frozen { get; init; }

    public override bool Choosing => Area == TokenNames.Region && Region is null;
}

/// <summary>
/// Asks the compositor for the windows on this output, for the region picker <paramref name="Picker"/> to snap to; the answer names it, so a
/// picker opened since ignores it.
/// </summary>
public sealed record ListWindows( int Picker ) : Effect;

/// <summary>Holds a freeze's pixels for this showing. An empty PNG is encoded from the raster after the overlay returns.</summary>
public sealed record InstallFrozenAsset( AssetId Asset, ReadOnlyMemory<byte> Png, RasterPixels? Pixels = null ) : Effect
{
    /// <summary>The other monitors' frozen desktops, held with the toolbar monitor's until the freeze ends.</summary>
    public ImmutableArray<FrozenTilePixels> Tiles { get; init; } = [];
}

public sealed record ClearFrozenAsset : Effect;

/// <summary>
/// The toolbar moved to another monitor of a freeze of every monitor: screenshots, region picks and text recognition read that monitor's
/// tile from now on, whose pixels came with the freeze.
/// </summary>
public sealed record SwitchFrozenDesktop( AssetId Asset ) : Effect;

public sealed record DecodeBackgroundImage( OperationId Operation, AssetId Asset, Session Snapshot ) : OperationRequest<BackgroundDecodeResult>( Operation );

/// <summary>A background decode either delivers pixels or defers because the shared codec is busy.</summary>
public abstract record BackgroundDecodeResult( AssetId Asset );

public sealed record BackgroundDecodeDeferred( AssetId Asset ) : BackgroundDecodeResult( Asset );

public sealed record BackgroundDecoded( AssetId Asset, RasterPixels? Pixels ) : BackgroundDecodeResult( Asset );

public sealed record InstallBackgroundPixels( AssetId Asset, RasterPixels? Pixels ) : Effect;

/// <summary>A frozen desktop: the raster to draw, with its PNG, or with no PNG yet when the capture was raw.</summary>
public sealed record FrozenCaptured( SceneId Scene, FrozenBackground Background, ReadOnlyMemory<byte> Png, RasterPixels? Pixels = null )
{
    public FrozenBackground Background { get; init; } = Pixels is { } raw ? Background with { PixelSize = new( raw.Width, raw.Height ) } : Background;

    /// <summary>Completed source quality, shown only when this capture is accepted and installed.</summary>
    public bool LowerResolution { get; init; }

    /// <summary>The pixels of the background's tiles, one per other monitor.</summary>
    public ImmutableArray<FrozenTilePixels> TilePixels { get; init; } = [];
}

/// <summary>
/// Freezes the desktop for zoom, an explicit hold or a <see cref="Redaction"/>. An explicit hold requires verified pixels;
/// a redaction also refuses pixels that do not match this output.
/// Either way the pixels stay in memory for this showing and never enter the session.
/// </summary>
public sealed record CaptureBackground( OperationId Operation, SceneId Scene ) : OperationRequest<FrozenCaptured>( Operation )
{
    public bool RequireVerified { get; init; }

    public bool Redaction { get; init; }

    /// <summary>Every monitor taking part freezes, each into a tile of its own, not only the toolbar's.</summary>
    public bool EveryMonitor { get; init; }

    /// <summary>
    /// The toolbar's monitor is frozen already, on its own, under this asset: a freeze of every monitor keeps those pixels as its tile, under
    /// the same asset, and takes only the other monitors as they are now. None takes the toolbar's monitor as it is now too.
    /// </summary>
    public AssetId? KeptAsset { get; init; }
}

public sealed record StartReviewPreparation( OperationId Operation, Session Snapshot, bool Annotated ) : OperationRequest<ReviewImage>( Operation );

/// <summary>Copies a picked colour as text.</summary>
public sealed record ClipboardWrite( string Mime, string Text, OperationId Operation )
    : OperationRequest<OperationMessage>( Operation );

/// <summary>Copies the text editor's selection; the completion names the range a cut removes once the copy succeeds.</summary>
public sealed record TextClipboardWrite( string Mime, string Text, OperationId Operation, TextCopied Completion ) : OperationRequest<TextCopied>( Operation );

/// <summary>Reads an image from the clipboard as a new scene.</summary>
public sealed record ClipboardRead( OperationId Operation, ImmutableArray<string> Mimes ) : OperationRequest<ImportedImage>( Operation );

/// <summary>Reads clipboard text for the colour picker.</summary>
public sealed record ColorClipboardRead( OperationId Operation ) : OperationRequest<string>( Operation );

/// <summary>Chooses a PNG or JPEG file to import as a new scene.</summary>
/// <summary>Asks for a PDF and renders what the session has room for: <paramref name="MostPages"/> pages, <paramref name="MostBytes"/> of images.</summary>
/// <summary>Starts a screen recording; it completes when the first frame arrives, or fails.</summary>
public sealed record StartScreenRecording( OperationId Operation, bool RememberScreen ) : OperationRequest<RecordingBegun>( Operation )
{
    /// <summary>The desktop asks which screen, and the overlay must be out of the way for that.</summary>
    public override bool Choosing => true;
}

/// <summary>The recorder has its first frame, and the overlay can come back.</summary>
public sealed record RecordingBegun;

/// <summary>Stops the recording and saves it, or saves one left by a crash.</summary>
public sealed record FinishScreenRecording( OperationId Operation, bool Recover ) : OperationRequest<OperationMessage>( Operation );

/// <summary>Deletes what a crash left of a recording.</summary>
public sealed record DiscardScreenRecording : Effect
{
    public string? Condition { get; init; }
}

/// <summary>Ends a recorder whose start was given up on, and deletes what it wrote.</summary>
public sealed record AbandonScreenRecording : Effect;

public sealed record ImportPdfFile( OperationId Operation, int MostPages, long MostBytes ) : OperationRequest<ImportedPdf>( Operation )
{
    public override bool Choosing => true;
}

/// <summary>A PDF's rendered pages, named after its file, and how many pages were left out for lack of room.</summary>
public sealed record ImportedPdf( string Name, ImmutableArray<ImportedImage> Pages, int LeftOut );

public sealed record OpenFileDialog( OperationId Operation ) : OperationRequest<ImportedImage>( Operation )
{
    public override bool Choosing => true;
}

/// <summary>Chooses an image file to insert as an object into a scene.</summary>
public sealed record InsertImageFile( OperationId Operation, SceneId Scene ) : OperationRequest<ShapeClipboardResult>( Operation )
{
    public override bool Choosing => true;
}

public sealed record ImportedImage( AssetInfo Asset, ReadOnlyMemory<byte> Png, string Name, SceneId? ExistingScene = null, bool ObjectAsset = false )
{
    public bool AnySessionReference { get; init; }
}

public sealed record InstallImageAsset( AssetId Asset, ReadOnlyMemory<byte> Png ) : Effect;

public sealed record LoadImage( OperationId Operation, SceneId Scene, AssetId? Asset = null ) : OperationRequest<ImportedImage>( Operation )
{
    public bool AnySessionReference { get; init; }
}

/// <summary>Adds <see cref="Region"/> of the <see cref="Frozen"/> desktop, both chosen in the region picker, as an image object.</summary>
public sealed record CaptureRegionObject( OperationId Operation, SceneId Scene, Viewport Viewport ) : OperationRequest<ShapeClipboardResult>( Operation )
{
    public Rect2 Region { get; init; }

    public AssetId Frozen { get; init; }
}

public sealed record SampleScreen( OperationId Operation, Point2 Point ) : OperationRequest<Rgba>( Operation );

/// <summary>
/// Reads the text in <paramref name="Region"/> of the frozen desktop <paramref name="Screen"/>, given in the desktop's own coordinates,
/// which span <paramref name="Viewport"/>, and copies it to the clipboard. The text itself never comes back.
/// </summary>
public sealed record RecognizeText( OperationId Operation, AssetId Screen, Rect2 Region, Size2 Viewport, string Languages )
    : OperationRequest<TextRecognized>( Operation );

/// <summary>How many characters went to the clipboard, and whether some bytes were not valid text.</summary>
public sealed record TextRecognized( int Characters, bool Unreadable );

public sealed record LaunchConfigurator( OperationId Operation, string? Section = null, ConfiguratorFieldTarget? Field = null, string? Search = null )
    : OperationRequest<OperationMessage>( Operation );

/// <summary>Opens the companion About window for this overlay's build; the overlay is unmapped while it is open.</summary>
public sealed record LaunchAbout( OperationId Operation ) : OperationRequest<OperationMessage>( Operation );

/// <summary>
/// Opens <paramref name="Target"/>, a file, a folder or a page, for the tray item <paramref name="Link"/>. The desktop may first ask which
/// application to use, so the overlay is unmapped while it is open.
/// </summary>
public sealed record LaunchTrayLink( OperationId Operation, string Link, string Target ) : OperationRequest<OperationMessage>( Operation );

/// <summary>A tray link has opened or failed to. The tray reports it in its own words and releases <paramref name="Result"/>.</summary>
public sealed record TrayLinkFinished( OperationId Operation, OperationCompletion<OperationMessage> Result ) : Effect;

public sealed record SetCursor( string Shape ) : Effect;

public sealed record EnableTextInput( Rect2? CursorRect ) : Effect;

public sealed record Exit( string Reason ) : Effect;

/// <summary>Opens the folder that holds a saved file in the desktop's file manager.</summary>
public sealed record OpenFolder( string File, bool FileVerified = false ) : Effect;

/// <summary>Compares this build with the source repository's main branch; the result is shown when it arrives.</summary>
public sealed record CheckForUpdates : Effect;

public sealed record CancelOperation( OperationId Operation ) : Effect;

public sealed record SaveStyleLibrary( ImmutableArray<ToolPreset> Presets, ImmutableArray<ColorPalette> Palettes, ImmutableArray<PresetSlot?> Slots ) : Effect
{
    public bool AnnounceSuccess { get; init; } = true;
}

public sealed record Outcome( bool Handled, ImmutableArray<Effect> Effects )
{
    public static Outcome Ignored { get; } = new( false, [] );

    public static Outcome Consumed { get; } = new( true, [] );

    internal static Outcome ConsumedWithoutFrame { get; } = new( true, [] ) { RequestsFrame = false };

    /// <summary>Whether the host should repaint after this input, independently of whether routing consumed it.</summary>
    public bool RequestsFrame { get; init; } = Handled;

    internal WorkerNotice? Refusal { get; init; }

    private bool HasResult => !Effects.IsEmpty || Refusal is not null;

    public static Outcome With( params Effect[] effects ) => new( true, [.. effects] );

    internal static Outcome Refused( WorkerNotice reason ) => Consumed with { Refusal = reason };

    /// <summary>Both outcomes' effects, handled if either was; when one side adds nothing, the other side is the answer and nothing is made.</summary>
    public Outcome Combine( Outcome other )
    {
        var handled = Handled || other.Handled;
        var repaint = RequestsFrame || other.RequestsFrame;
        if ( !HasResult && !other.HasResult )
        {
            return (handled, repaint) switch
            {
                (true, true ) => Consumed,
                (true, false ) => ConsumedWithoutFrame,
                (false, false ) => Ignored,
                _ => new( false, [] ) { RequestsFrame = true }
            };
        }

        if ( !other.HasResult && Handled == handled && RequestsFrame == repaint )
        {
            return this;
        }

        if ( !HasResult && other.Handled == handled && other.RequestsFrame == repaint )
        {
            return other;
        }

        return new( handled, Effects.AddRange( other.Effects ) ) { RequestsFrame = repaint, Refusal = Refusal ?? other.Refusal };
    }
}

public sealed record CopyShapes( OperationId Operation, Session Snapshot, ImmutableArray<Shape> Shapes, bool Cut, bool AsImage )
    : OperationRequest<ShapeClipboardResult>( Operation );

public sealed record CopyMarkdown( OperationId Operation, string Text, int ItemCount ) : OperationRequest<ShapeClipboardResult>( Operation );

public sealed record ReadPaste( OperationId Operation, SceneId Scene, bool AsNotes = false ) : OperationRequest<ShapeClipboardResult>( Operation );

public sealed record PasteAsset( AssetInfo Metadata, ReadOnlyMemory<byte> Bytes );

public enum ObjectPlacement
{
    Pointer, Contained, Exact
}

/// <summary>A shape clipboard operation either pastes shapes or reports what it copied.</summary>
public abstract record ShapeClipboardResult;

public enum PasteOrigin
{
    Clipboard, ImageFile, Capture
}

public sealed record PastedShapes(
    SceneId Scene,
    ImmutableArray<Shape> Shapes,
    ImmutableArray<PasteAsset> Assets,
    string Identity,
    string Label = "Paste",
    ObjectPlacement Placement = ObjectPlacement.Pointer,
    PasteOrigin Origin = PasteOrigin.Clipboard ) : ShapeClipboardResult;

public sealed record PastedCanvasText( SceneId Scene, string? Text, bool AsNotes = false ) : ShapeClipboardResult;

public sealed record CopiedShapes( SceneId Scene, ImmutableArray<Shape> Shapes, bool Cut, bool SystemPublished ) : ShapeClipboardResult
{
    public WorkerNotice? Feedback { get; init; }
}

public sealed record DecodeObjectImage( OperationId Operation, AssetId Asset, Session Snapshot ) : OperationRequest<ObjectPixelsReady>( Operation );

public sealed record ObjectPixelsReady( AssetId Asset, RasterPixels? Pixels, bool Deferred = false );

public sealed record InstallObjectPixels( AssetId Asset, RasterPixels? Pixels, bool Deferred ) : Effect;

public sealed record ReadTextClipboard( OperationId Operation, Guid Generation, int Revision ) : OperationRequest<TextPaste>( Operation );

public sealed record TextPaste( Guid Generation, int Revision, string Text );

public sealed record TextCopied( Guid Generation, int Revision, bool Cut, ImmutableArray<(int Start, int End)> Ranges );
