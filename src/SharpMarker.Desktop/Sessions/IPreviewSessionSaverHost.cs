using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Desktop;

/// <summary>What <see cref="PreviewSessionSaver"/> asks of the panel that owns it. Every member runs on the owner thread.</summary>
internal interface IPreviewSessionSaverHost
{
    bool Quitting { get; }

    bool ProfileAvailable { get; }

    string StateDirectory { get; }

    PreviewSessionFiles SessionFiles { get; }

    PreviewSessionFiles? CurrentSessionFiles { get; }

    bool CanAutosave { get; }

    bool AutosaveBlocked { get; }

    void StartAutosave( Session snapshot );

    void OnSaveAccepted( Session savedSnapshot, SessionOperationResult result, ImmutableArray<RecentSessionItem> recent,
        DamagedSessionCopies damagedCopies, bool explicitFile, Guid drawingId, SessionInfo savedInfo );
}
