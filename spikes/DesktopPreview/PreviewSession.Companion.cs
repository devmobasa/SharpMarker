using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewSession
{
    internal Func<OperationRequest, CancellationToken, Task<OperationCompletion>>? CompanionRequested { get; set; }

    internal Task CompanionWork { get; private set; } = Task.CompletedTask;

    private Task RunCompanionEffect( OperationRequest request ) => RunOperation( request, stop =>
    {
        var companion = CompanionRequested;
        if ( companion is null )
        {
            return Task.FromResult( request.Fail( "The Settings/About companion is unavailable." ) );
        }

        return companion( request, stop );
    }, suppress: true );
}
