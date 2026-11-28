using SharpMarker.Config;
using SharpMarker.Interaction.Operations;
using SharpMarker.Services;
using SharpMarker.Services.Diagnostics;
using SharpMarker.Services.Shortcuts;
using SharpMarker.Services.Tray;
using SharpMarker.Services.Updates;

namespace SharpMarker.App;

internal sealed record TrayRequested( TrayAction Action ) : OwnerResult;

/// <summary>A global shortcut's edge, on the owner thread.</summary>
internal sealed record ShortcutReceived( ShortcutEdge Edge ) : OwnerResult;

/// <summary>A global shortcuts generation ended: its source can no longer deliver a held key's release.</summary>
internal sealed record ShortcutsLost( long Generation ) : OwnerResult;

/// <summary>logind reports the session locked.</summary>
internal sealed record SessionLocked : OwnerResult;

internal sealed record ActivationRequested( ControlRequest Request, bool Rejected = false ) : OwnerResult;

internal sealed record CommandHistoryAsked( CommandHistoryRequest Request ) : OwnerResult;

internal sealed record UpdateChecked( UpdateResult Result, bool Manual ) : OwnerResult;

/// <summary>Copy debug info finished: whether the report reached the clipboard.</summary>
internal sealed record DebugInfoCopied( bool Copied, WorkerNotice? Feedback = null ) : OwnerResult;

internal sealed record BackgroundSetupFinished( string? Path, string? Failure, ConfiguratorFieldTarget? Field = null ) : OwnerResult;

internal sealed record DesktopNotificationFinished( WorkerNotice? Failure ) : OwnerResult;
