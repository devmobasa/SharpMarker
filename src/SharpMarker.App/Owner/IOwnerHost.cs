using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Services.Capture;
using SharpMarker.Services.Clipboard;

namespace SharpMarker.App;

/// <summary>What owner collaborators ask of the application that owns them. Every member is read or called on the owner thread.</summary>
internal interface IOwnerHost
{
    /// <summary>Whether an overlay is shown now.</summary>
    bool HasOverlay { get; }

    /// <summary>Whether the overlay shown now has activated.</summary>
    bool OverlayActivated { get; }

    /// <summary>The overlay's raster scale; 1 while hidden.</summary>
    float OverlayScale { get; }

    /// <summary>The identity of the overlay shown now, compared by reference; null while hidden.</summary>
    object? OverlayIdentity { get; }

    /// <summary>Asks the overlay shown now for a frame; does nothing while hidden.</summary>
    void RequestFrame( );

    /// <summary>Refreshes one image asset, or all of them, on the overlay shown now; does nothing while hidden.</summary>
    void RefreshAssets( AssetId? asset = null );

    /// <summary>Yields keyboard focus so a companion or external window can take it; does nothing while hidden.</summary>
    void YieldKeyboardForWindow( );

    /// <summary>Whether the owner loop is stopping.</summary>
    bool Stopped { get; }

    /// <summary>The application's one runtime configuration.</summary>
    AppConfig Config { get; }

    /// <summary>The configuration file as last accepted, with its issues.</summary>
    ConfigLoadResult Loaded { get; }

    /// <summary>The application text in the selected interface language.</summary>
    ApplicationText LanguageText { get; }

    ClipboardService Clipboard { get; }

    /// <summary>Runs an effect through every owner, as the controller's own effects are run.</summary>
    void Effects( Effect effect );

    /// <summary>Runs an outcome's effects, then asks the overlay shown for a frame.</summary>
    void Run( Outcome outcome );

    /// <summary>Handles a result as if it had come from the completion queue.</summary>
    void Handle( OwnerResult result );

    /// <summary>Starts an operation's worker after the overlay's transparent frame; the operation table decides whether it unmaps the overlay.</summary>
    void BeginAcquisition<T>( OperationRequest<T> request, Func<CancellationToken, Task<OperationCompletion<T>>> work, IDisposable? owned = null )
        where T : notnull;

    /// <summary>Starts an operation's worker after the overlay's transparent frame; <paramref name="interactive"/> unmaps the overlay meanwhile.</summary>
    void BeginAcquisition<T>( OperationId operation, Func<CancellationToken, Task<OperationCompletion<T>>> work, IDisposable? owned, bool interactive )
        where T : notnull;

    /// <summary>Creates the worker-safe bridge that reports acquisition boundaries to the owner thread.</summary>
    AcquisitionLifecycle Acquisition( OperationId operation );

    /// <summary>Hands an operation's completion to the controller and runs its effects.</summary>
    void ApplyCompletion( OperationId operation, OperationCompletion completion );

    /// <summary>Runs <paramref name="work"/> on the settings worker, after every write queued before it; shutdown waits for it.</summary>
    void QueueSettingsWork( Action work );
}
