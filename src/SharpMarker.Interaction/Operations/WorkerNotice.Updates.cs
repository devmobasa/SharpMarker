using SharpMarker.Interaction.Localization;
namespace SharpMarker.Interaction.Operations;

public sealed record UpdateCurrentNotice( string Version ) : WorkerNotice
{
    public override string Format( UiText text ) => text.Workers.UpdateCurrent( Version );
}

public sealed record UpdateSourceAvailableNotice( string Main, string Revision, string Checkout ) : WorkerNotice
{
    public override string Format( UiText text ) => text.Workers.UpdateSourceAvailable( Main, Revision, Checkout );
}

public sealed record UpdateFailedNotice( WorkerNotice Reason ) : WorkerNotice
{
    public override string Format( UiText text ) => text.Workers.UpdateFailed( Reason.Format( text ) );
}

public sealed record UpdateSkippedNotice( WorkerNotice Reason ) : WorkerNotice
{
    public override string Format( UiText text ) => text.Workers.UpdateSkipped( Reason.Format( text ) );
}

public sealed record GitCheckFailedNotice( WorkerNotice Reason ) : WorkerNotice
{
    public override string Format( UiText text ) => text.Workers.GitCheckFailed( Reason.Format( text ) );
}

public sealed record ReleaseHttpFailedNotice( int Code ) : WorkerNotice
{
    public override string Format( UiText text ) => text.Workers.ReleaseHttpFailed( Code );
}

public sealed record ReleaseAvailableNotice( string Candidate, string Current, string Page ) : WorkerNotice
{
    public override string Format( UiText text ) => text.Workers.ReleaseAvailable( Candidate, Current, Page );
}
