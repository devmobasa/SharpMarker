using Microsoft.Extensions.Logging;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Services.Persistence;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.App;

internal sealed partial class ActiveApplication
{
    /// <summary>App failure conditions, held through opening commands or offered to the Decision queue.</summary>
    private readonly FailureGateway _failures;

    private readonly ShowNotices _showNotices;

    /// <summary>The overlay's connection failed. That is told while the user still waits for the overlay, not after a hide.</summary>
    private void TellTransportFailure( Exception error )
    {
        if ( Showing.State.IsAwaited )
        {
            _showNotices.Failed( error );
        }
    }

    /// <summary>The loop ended with a failure. A launch that was to open the overlay tells it, unless the overlay came up or was stopped.</summary>
    private void TellFailedLaunch( Exception error )
    {
        if ( StartupFailure.Concerns( _launch ) && !Showing.Stopped && !Showing.HasActivated )
        {
            _showNotices.Failed( error );
        }
    }

    private void ShowStorageNotices( LoadResult restored )
    {
        if ( restored.Value is not null )
        {
            _controller.ObserveSessionLimits( );
        }

        if ( SessionStorageNotices.ShapeLimit( restored.Value ) is { } limited )
        {
            _logger.LogWarning( "{SessionLimit}", limited.Diagnostic );
        }

        if ( SessionStorageNotices.Storage( restored.Value ) is { } storageWarning )
        {
            _logger.LogWarning( "{StorageWarning}", storageWarning.Diagnostic );
            if ( storageWarning is SessionStorageWarningNotice storage )
            {
                var notice = new StorageDecisionNotice( storage.SizeMiB, storage.ThresholdMiB, Path.GetFileName( _persistence.ActivePath ) );
                _controller.ShowDecision( new( DecisionKind.SessionStorage, notice.ToString( ), notice, DecisionResolution.Sessions ) );
            }
        }

        if ( !restored.MissingImages.IsEmpty )
        {
            _controller.MissingImagesFound( restored.MissingImages );
        }

        foreach ( var directory in new[] { _paths.StateDirectory, _paths.SessionsDirectory, Path.GetDirectoryName( _configStore.WritePath )! } )
        {
            if ( NativeFiles.PrivateDirectoryIssue( directory ) is { } issue )
            {
                var warning = _controller.UiText.Configuration.SharedStateDirectory( issue.ResolvedPath );
                _logger.LogWarning( "{StorageWarning}", NativeFiles.PrivateDirectoryWarning( directory ) );
                _controller.Tell( _controller.State.Notices.Text is { } notice ? _controller.UiText.AppNotices.NoticeAndWarning( notice, warning ) : warning );
            }
        }
    }
}
