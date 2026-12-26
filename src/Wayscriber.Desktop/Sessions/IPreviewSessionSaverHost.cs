using System.Collections.Immutable;
using Wayscriber.Domain;
using Wayscriber.Interaction;
using Wayscriber.Services.Persistence;

namespace Wayscriber.Desktop;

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
