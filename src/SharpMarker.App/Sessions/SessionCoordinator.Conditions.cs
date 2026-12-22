using Microsoft.Extensions.Logging;
using SharpMarker.Config;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App;

internal sealed partial class SessionCoordinator
{
    private static (DecisionResolution Resolution, ConfiguratorFieldTarget? Field) SaveResolution( SessionOperationResult result )
    {
        if ( result.Error == SessionOperationError.SavedNotFlushed )
        {
            return (DecisionResolution.Sessions, null);
        }

        return result.SaveError switch
        {
            SaveError.FileSizeCap => (DecisionResolution.Settings, ConfiguratorFieldTarget.SessionFileSize),
            SaveError.MissingAsset => (DecisionResolution.Sessions, null),
            SaveError.Locked or SaveError.Conflict or SaveError.AssetLimit or SaveError.TooLarge => (DecisionResolution.Sessions, null),
            SaveError.InvalidDocument => (DecisionResolution.Sessions, null),
            SaveError.InvalidExisting or SaveError.Io => (DecisionResolution.SaveAs, null),
            _ => OperationResolution( result.Error )
        };
    }

    private static (DecisionResolution Resolution, ConfiguratorFieldTarget? Field) OperationResolution( SessionOperationError? error ) => error switch
    {
        SessionOperationError.Locked or SessionOperationError.SourceChanged or SessionOperationError.LoadFailed => (DecisionResolution.Sessions, null),
        _ => (DecisionResolution.SaveAs, null)
    };

    /// <summary>
    /// After a session is opened: a card when it came from its backup, because the changes made after that save are missing. It stays through
    /// later saves, which do not bring those changes back. What the load could not restore is logged.
    /// </summary>
    internal void RefreshBackupCondition( )
    {
        var lostUndo = _persistence.LostUndo;
        if ( !lostUndo.IsEmpty )
        {
            var reasons = string.Join( ", ", lostUndo.Select( warning => warning.Reason ).Distinct( ) );
            _logger.LogWarning( "Some undo steps of session {Path} could not be restored: {Reasons}", _persistence.ActivePath, reasons );
        }

        if ( _persistence is not { OpenedBackup: { } backup, SavedAtUtc: { } savedAt } )
        {
            _controller.RemoveDecision( DecisionKind.SessionBackup );

            return;
        }

        _logger.LogWarning( "Opened the backup of session {Path} saved at {SavedAt}, because reading the file gave {Error}; damaged copy: {DamagedCopy}",
            _persistence.ActivePath, savedAt, backup.RootError, backup.DamagedCopy );

        var notice = new OpenedBackupNotice( Path.GetFileName( _persistence.ActivePath ), savedAt, backup.RootError == LoadError.NotFound,
            Path.GetFileName( backup.DamagedCopy ), !lostUndo.IsEmpty );

        _controller.ShowDecision( new( DecisionKind.SessionBackup, notice.ToString( ), notice, DecisionResolution.Sessions ) );
    }

    /// <summary>A card for a saved session that did not open at launch. It stays until a session is opened or created.</summary>
    internal void TellUnopened( SessionStartup startup )
    {
        if ( startup.Unopened is not { } unopened )
        {
            return;
        }

        var notice = new UnopenedSessionNotice( Path.GetFileName( startup.Home.Path ), SessionFailureReason.Of( unopened ), languages );
        _controller.ShowDecision( new( DecisionKind.SessionUnopened, startup.Home.Path, notice, DecisionResolution.Sessions ) );
    }

    private void RefreshStorageCondition( )
    {
        if ( _persistence.StorageWarning is SessionStorageWarningNotice storage )
        {
            var notice = new StorageDecisionNotice( storage.SizeMiB, storage.ThresholdMiB, Path.GetFileName( _persistence.ActivePath ) );
            _controller.ShowDecision( new( DecisionKind.SessionStorage, notice.ToString( ), notice, DecisionResolution.Sessions ) );
        }
        else
        {
            _controller.RemoveDecision( DecisionKind.SessionStorage );
        }
    }
}
