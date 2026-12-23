using Microsoft.Extensions.Logging;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Capture;
using SharpMarker.Services.Clipboard;
using SharpMarker.Services.Images;

namespace SharpMarker.App;

/// <summary>
/// What content transfer asks of the rest of the application: the frozen desktop the overlay holds, which a copied picture and the
/// background decode read; the boundaries an acquisition's worker reports, which a chosen image waits on; and the image chooser command.
/// </summary>
internal sealed record ContentHooks( Func<FrozenDesktop?> Frozen, Func<OperationId, AcquisitionLifecycle> Acquisition, Func<HelperCommand?> Picker );

/// <summary>
/// What comes into the overlay and goes out of it on the owner thread: the clipboard and its shape channel, image import, insertion,
/// paste and the installing of image assets, and the image decodes with the shared codec they and the other workers decode in.
/// </summary>
internal sealed partial class ContentTransfer : IOwnerParticipant
{
    private readonly InteractionController _controller;

    private readonly OwnerCompletionQueue<OwnerResult> _completions;

    private readonly OperationWorkers _workers;

    private readonly ILogger _logger;

    private readonly IOwnerHost _host;

    private readonly SessionPersistence _persistence;

    private readonly ContentHooks _hooks;

    private readonly ClipboardService _clipboard;

    private readonly ImageDecodeSlot _imageDecodeSlot = new( );

    private readonly ImageDecodeCoordinator _imageDecodes;

    private readonly TimeProvider _time;

    /// <summary>Takes what the owner context gives; the image decodes show and refresh through the application's overlay.</summary>
    internal ContentTransfer( OwnerContext context, SessionPersistence persistence, ContentHooks hooks )
    {
        _controller = context.Controller;
        _completions = context.Completions;
        _workers = context.Workers;
        _logger = context.Logger;
        _host = context.Host;
        _persistence = persistence;
        _hooks = hooks;
        _time = context.Time;
        _clipboard = new( _time );

        Action<AssetId>? installed = null;
#if WAYSCRIBER_DIAGNOSTICS
        installed = WriteZoomReady;
#endif

        _imageDecodes = new( _controller, session => new( persistence.RetainSnapshot( session ), persistence.PendingAssets ), _workers, _imageDecodeSlot,
            _host.Effects, ( ) => _host.Overlay is not null, asset => _host.Overlay?.RefreshAssets( asset ), context.Time, installed );
    }

#if WAYSCRIBER_DIAGNOSTICS
    /// <summary>Tells the overlay proof, which waits for this line, that the frozen desktop has its pixels.</summary>
    private void WriteZoomReady( AssetId asset )
    {
        if ( _controller.State.Viewport.Frozen?.Asset == asset )
        {
            Console.Error.WriteLine( "[zoom-ready]" );
        }
    }
#endif

    /// <summary>The clipboard every copy, read and capture delivery goes through.</summary>
    internal ClipboardService Clipboard => _clipboard;

    /// <summary>The one image codec slot decodes, imports, the clipboard, captures and session files share.</summary>
    internal ImageDecodeSlot Codec => _imageDecodeSlot;

    /// <summary>The background and object image decodes the renderer reads.</summary>
    internal ImageDecodeCoordinator Decodes => _imageDecodes;

    /// <summary>The overlay shown now; null while hidden.</summary>
    private WaylandOverlayRuntime? Overlay => _host.Overlay;

    /// <summary>The clipboard effects, then the image effects.</summary>
    public bool TryHandle( Effect effect ) => ClipboardEffect( effect ) || ImageEffect( effect );
}
