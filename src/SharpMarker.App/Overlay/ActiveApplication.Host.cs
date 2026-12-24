using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Capture;
using SharpMarker.Services.Clipboard;
using SharpMarker.Services.Images;

namespace SharpMarker.App;

/// <summary>What the owner collaborators read of the application, and what the showing lifecycle asks of it at its points.</summary>
internal sealed partial class ActiveApplication
{
    internal WaylandOverlayRuntime? Overlay => Showing.Overlay;

    public bool HasOverlay => Overlay is not null;

    public bool OverlayActivated => Overlay?.HasActivated == true;

    public float OverlayScale => Overlay?.RasterScale ?? 1;

    public object? OverlayIdentity => Overlay;

    public void RequestFrame( ) => Overlay?.RequestFrame( );

    public void RefreshAssets( AssetId? asset = null ) => Overlay?.RefreshAssets( asset );

    public void YieldKeyboardForWindow( ) => Overlay?.YieldKeyboardForWindow( );

    public bool Stopped => Showing.Stopped;

    public AppConfig Config => Settings.Config;

    public ConfigLoadResult Loaded => Settings.Loaded;

    public ApplicationText LanguageText => Settings.LanguageText;

    public void QueueSettingsWork( Action work ) => Settings.QueueSettingsWork( work );

    public ClipboardService Clipboard => Content.Clipboard;

    public void BeginAcquisition<T>( OperationRequest<T> request, Func<CancellationToken, Task<OperationCompletion<T>>> work, IDisposable? owned = null )
        where T : notnull => Capture.BeginAcquisition( request, work, owned );

    public void BeginAcquisition<T>( OperationId operation, Func<CancellationToken, Task<OperationCompletion<T>>> work, IDisposable? owned, bool interactive )
        where T : notnull => Capture.BeginAcquisition( operation, work, owned, interactive );

    public AcquisitionLifecycle Acquisition( OperationId operation ) => Capture.Acquisition( operation );

    public void Run( Outcome outcome )
    {
        foreach ( var effect in outcome.Effects )
        {
            Effects( effect );
        }

        Overlay?.RequestFrame( );
    }

    /// <summary>A reload changed the toggle shortcut: a hold ends, then the portal binds the new trigger.</summary>
    private void ToggleShortcutChanged( )
    {
        Showing.EndHold( );
        Desktop.RebindToggleShortcut( );
    }

    /// <summary>
    /// The showing lifecycle's overlay, made with the application's effects, its asset reader and the image decodes' answers. The output is a
    /// wish - when it is not connected, the compositor chooses, and the opening says so.
    /// </summary>
    private WaylandOverlayRuntime CreateOverlay( WaylandRuntimeOptions options, string? output, string? activationToken )
    {
        var decodes = Content.Decodes;

        return new( _controller, Effects, Capture.ReadRenderAsset, _time, _logger, options, output, activationToken: activationToken,
            decodedAssets: decodes.ReadPixels, backgroundPending: decodes.IsPending, pixelsConsumed: decodes.PixelsConsumed,
            decodeAgain: decodes.DecodeAgain );
    }

    /// <summary>The image chooser companion, or the session chooser when <paramref name="session"/>; null when the companion is missing.</summary>
    private HelperCommand? PickerCommand( bool session = false ) => Desktop.CompanionCommand( [session ? LocalNames.PickSession : LocalNames.PickPng] );

    /// <summary>
    /// The overlay hid and dropped what the next showing would have opened with. The rest hides in the order it always has: an automatic update
    /// check may run, the controller suspends, the workers of the showing are cancelled, the session it showed is saved when
    /// <paramref name="activated"/>, an acquisition's dialog is forgotten and the background pixels are retired.
    /// </summary>
    private void OverlayHidden( bool activated, bool countTourHide )
    {
        Desktop.Hidden( );
        foreach ( var effect in _controller.Suspend( countTourHide )
                     .Effects )
        {
            Effects( effect );
        }

        _workers.CancelAll( Sessions.FileFlight, _controller.State.Operations );
        Sessions.Hidden( activated );
        Capture.Hidden( );
        Content.Decodes.Hidden( );
    }
}

file static class LocalNames
{
    internal const string PickPng = "--pick-png";

    internal const string PickSession = "--pick-session";
}
