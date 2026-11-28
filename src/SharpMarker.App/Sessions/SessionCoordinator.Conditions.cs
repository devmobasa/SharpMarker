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
