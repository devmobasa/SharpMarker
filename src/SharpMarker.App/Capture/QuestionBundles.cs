using System.Text.Json;
using Microsoft.Extensions.Logging;
using SharpMarker.Foundation;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Services;
using SharpMarker.Services.Capture;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App;

internal sealed class QuestionBundles( OwnerContext context, SessionPersistence persistence, Func<FrozenDesktop?> frozenAsset )
{
    internal Task<RemoteCommandReply> Write( QuestionResult.Send answer, string question, UiText text, CancellationToken stop )
    {
        if ( frozenAsset( ) is not { } frozen || frozen.Id != answer.View.Frozen?.Asset )
        {
            return Task.FromResult( new RemoteCommandReply( RemoteReplyCode.Unavailable ) );
        }

        var snapshot = persistence.RetainSnapshot( answer.Snapshot );
        var pending = persistence.PendingAssets;
        var captures = context.Host.Config.Capture.ScreenshotDirectory;
        var capturedAt = context.Time.GetUtcNow( );
        var antialiasing = context.Controller.Antialiasing;
        var colors = context.Controller.ExportColors;
        var writer = new CaptureBundleWriter( context.Time.GetUtcNow( ) );

        var work = Task.Run( ( ) =>
        {
            using ( snapshot )
            {
                try
                {
                    var pixels = frozen.Pixels( stop );
                    if ( pixels is null )
                    {
                        return new RemoteCommandReply( RemoteReplyCode.Unavailable );
                    }

                    var assets = SnapshotAssets.Reader( snapshot, frozen, pending, stop );
                    var bundle = writer.Save( captures, question, pixels.Value, answer.Snapshot, answer.View, answer.Region, assets,
                        text.Capture, stop, antialiasing, colors, answer.DrawingOrder );

                    context.Captures.Record( new( capturedAt, bundle.Image, bundle.MarkCount != 0, Bundle: bundle ) );

                    return new RemoteCommandReply( RemoteReplyCode.Done, Data: JsonSerializer.SerializeToElement( bundle, CliJson.Default.CaptureBundle ) );
                }
                catch ( OperationCanceledException ) when ( stop.IsCancellationRequested )
                {
                    return new RemoteCommandReply( RemoteReplyCode.Unavailable );
                }
                catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
                {
                    context.Logger.LogWarning( error, "Could not write a capture bundle." );

                    return new RemoteCommandReply( RemoteReplyCode.Refused );
                }
            }
        } );

        context.Workers.JoinAtShutdown( work );

        return work;
    }
}
