using SharpMarker.Config;
using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Capture;

namespace SharpMarker.App;

internal sealed record ServiceProgress( OperationId Operation, int Done, int Total ) : OwnerResult;

/// <summary>A completion owns its typed result until the owner takes it, including queue-close and stale-drop paths.</summary>
internal sealed record ServiceCompleted : OwnerResult
{
    private OperationCompletion? _completion;

    internal OperationId Operation { get; }

    internal ServiceCompleted( OperationId operation, OperationCompletion completion )
    {
        Operation = operation;
        _completion = completion;
    }

    internal OperationCompletion Take( ) => Interlocked.Exchange( ref _completion, null ) ??
                                            throw new InvalidOperationException( "Completion already consumed" );

    public override void Dispose( ) => Interlocked
        .Exchange( ref _completion, null )
        ?.Dispose( );
}

/// <summary>The saved tour and tip state, read off the owner thread.</summary>
internal sealed record OnboardingFound( OnboardingDocument Document, bool BackgroundInstalled = false, bool DesktopEntryInstalled = false,
    string? ToggleKey = null, TourImportPreview? Import = null ) : OwnerResult;

internal sealed record TourDesktopFound( bool BackgroundInstalled, bool DesktopEntryInstalled, string? ToggleKey ) : OwnerResult;

/// <summary>The release marker as read for one showing of the overlay.</summary>
internal sealed record InstalledReleaseFound( WaylandOverlayRuntime Overlay, string? Release, long Revision ) : OwnerResult;

/// <summary>The compositor's windows on the overlay's output, in the viewport's coordinates, for the region picker that asked.</summary>
internal sealed record WindowsFound( int Picker, IReadOnlyList<PickerWindow> Windows ) : OwnerResult;

/// <summary>News of a recording from outside the owner thread.</summary>
internal abstract record RecordingSignal : OwnerResult;

/// <summary>The recorder stopped without being asked.</summary>
internal sealed record RecordingStopped( OperationId Start ) : RecordingSignal;

/// <summary>A worker requests discovery; only the owner may admit and stamp its scan.</summary>
internal sealed record RecordingDiscoveryRequested( bool Deleted = false ) : RecordingSignal;

/// <summary>A discovery completed for an owner-issued generation.</summary>
internal sealed record RecordingFound( SharpMarker.Interaction.Runtime.Core.RecordingFacts? Facts, long Revision ) : RecordingSignal;

/// <summary>An opening refresh always completes; a failed inspection carries no replacement facts.</summary>
internal sealed record RecordingRefreshed( RecordingFound? Found, long Revision ) : RecordingSignal;

/// <summary>A recorder given up on has ended.</summary>
internal sealed record RecordingAbandoned : RecordingSignal;
