using System.Collections.Immutable;
using Wayscriber.Interaction.Localization;

namespace Wayscriber.Interaction.Operations;

public sealed record NoOutputNamedNotice( string Name ) : WorkerNotice
{
    public override string Format( UiText text ) => text.Workers.NoOutputNamed( Name );
}

public sealed record CaptureBackendFailedNotice( string Backend, WorkerNotice Reason ) : WorkerNotice
{
    public override string Format( UiText text ) => text.Workers.CaptureBackendFailed( Backend, Reason.Format( text ) );
}

public sealed record CaptureBackendsFailedNotice( ImmutableArray<WorkerNotice> Reasons ) : WorkerNotice
{
    public override string Format( UiText text )
    {
        var reasons = string.Join( "; ", Reasons.Select( reason => reason.Format( text ) ) );

        return text.Workers.CaptureBackendsFailed( reasons );
    }
}
