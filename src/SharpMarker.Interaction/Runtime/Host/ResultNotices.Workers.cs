using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

internal sealed partial class ResultNotices
{
    private readonly HashSet<WorkerNoticeId> _helpersTold = [];

    internal void EndShowing( ) => _helpersTold.Clear( );

    internal void Completion( OperationCompletion completion )
    {
        if ( completion is OperationCompletion<OperationMessage> delivered && delivered.TryGetValue( out var message ) )
        {
            TryWorker( message.Feedback, message.Describe( owner.UiText ), message.SavedPath );
        }
        else if ( completion is OperationCompletion<ShapeClipboardResult> shapes && shapes.TryGetValue( out var value ) &&
                  value is CopiedShapes { Feedback: { } failure } )
        {
            TryWorker( failure, failure.Format( owner.UiText ) );
        }
        else
        {
            var feedback = completion.Failure?.Feedback ?? completion.Notice?.Feedback;
            var path = completion.Failure?.SavedPath;
            var repeated = path is not null && IsRepeatedHelper( feedback );
            var handled = TryWorker( feedback, completion.Describe( owner.UiText ), path );

            // The first missing-helper toast already supplies Setup and Open folder.
            if ( path is not null && (repeated || !handled) )
            {
                AttachFileActions( path );
            }
        }
    }

    internal bool TryWorker( WorkerNotice? feedback, string message, string? savedPath = null )
    {
        if ( ActionNotice( feedback ) is MissingImageNotice image )
        {
            owner.State.Notices.Clear( );
            MissingImage( image, message );

            return true;
        }

        if ( ActionNotice( feedback ) is not FixedWorkerNotice { Kind: var kind } || !IsMissingHelper( kind ) )
        {
            return false;
        }

        if ( !_helpersTold.Add( kind ) )
        {
            owner.State.Notices.Tell( message );

            return true;
        }

        NoticeAction? folder = null;
        if ( savedPath is { } path )
        {
            folder = new( LocalNames.Folder, owner.UiText.Feedback.OpenFolder, ( ) => owner.Operations.OpenFolder( path ) );
        }

        owner.Offer( LocalNames.HelperToast, message, new( LocalNames.Setup, owner.UiText.Feedback.Results[ResultTextKey.SetupCheck],
            ( ) => owner.Chrome.OpenConfigurator( ConfiguratorSections.Diagnostics ) ), folder );
        owner.State.Notices.Clear( );

        return true;
    }

    private static bool IsMissingHelper( WorkerNoticeId kind ) => kind is WorkerNoticeId.RecorderMissing or WorkerNoticeId.FfmpegMissing or
        WorkerNoticeId.RecognitionEngineMissing or WorkerNoticeId.PopplerMissing or
        WorkerNoticeId.ClipboardHelperMissing or WorkerNoticeId.NotificationHelperMissing or WorkerNoticeId.VideoEncoderMissing;

    internal bool IsRepeatedHelper( WorkerNotice? notice ) => ActionNotice( notice ) is FixedWorkerNotice { Kind: var kind } &&
        IsMissingHelper( kind ) && _helpersTold.Contains( kind );

    private static WorkerNotice? ActionNotice( WorkerNotice? notice ) => notice switch
    {
        ImportImageFailedNotice failed => ActionNotice( failed.Error ),
        AnnotatedCaptureUnavailableNotice failed => ActionNotice( failed.Reason ),
        SceneExportFailedNotice failed => ActionNotice( failed.Reason ),
        DrawingsUnavailableNotice failed => ActionNotice( failed.Reason ),
        BufferResolutionFallbackNotice fallback => ActionNotice( fallback.Message ),
        CaptureNeedsDirectNotice direct => ActionNotice( direct.Message ),
        CaptureDeliveredNotice { ClipboardFailure: { } failure } => ActionNotice( failure ),
        AboutClipboardFailedNotice failed => ActionNotice( failed.Reason ),
        ReplayCopiedNotice { Result: ClipboardFileResult.HelperMissing } => new FixedWorkerNotice( WorkerNoticeId.ClipboardHelperMissing ),
        _ => notice
    };

    internal void MissingImage( MissingImageNotice image, string message )
    {
        var session = owner.State.Session.Info.Id;
        var group = ImageGroup( image );

        owner.Offer( LocalNames.ImageToast, message, new( LocalNames.Retry, owner.UiText.Decisions.Retry, ( ) => RetryImage( image ) ),
            stands: ( ) => owner.State.Session.Info.Id == session && IsSameImage( image, group ) );
    }

    private GroupId? ImageGroup( MissingImageNotice image )
    {
        if ( image.Shape is { } shape && owner.State.Index.TryGet( shape, out var target ) )
        {
            return target?.Group;
        }

        return null;
    }

    private bool IsSameImage( MissingImageNotice image, GroupId? group )
    {
        var scene = owner.State.Scene;
        if ( scene.Id != image.Scene )
        {
            return false;
        }

        if ( image.Shape is not { } shape )
        {
            return scene.Background is ImageBackground background && background.Asset == image.Asset;
        }

        return owner.State.Index.TryGet( shape, out var target ) && target is not null && target.Group == group &&
               (owner.State.Kinds.For( target ).Capabilities & ShapeCapabilities.Image) != 0 &&
               ImageKind.Content( target ).Asset == image.Asset;
    }

    private Outcome RetryImage( MissingImageNotice image )
    {
        if ( image.Shape is { } shape )
        {
            return owner.Publisher.RetryImageObject( shape );
        }

        return owner.Execute( CommandNames.RetrySceneImage );
    }
}

file static class LocalNames
{
    internal const string HelperToast = "helper-missing";

    internal const string Setup = "setup";

    internal const string ImageToast = "image-missing";

    internal const string Retry = "retry";

    internal const string Folder = "folder";
}
