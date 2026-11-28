using SharpMarker.Interaction.Localization;
namespace SharpMarker.Interaction.Operations;

public sealed record SessionSaveFailedNotice( WorkerNotice? Code ) : WorkerNotice
{
    public override string Format( UiText text ) => text.Workers.SessionSaveFailed( Code?.Format( text ) );
}

public sealed record SessionStorageWarningNotice( long ThresholdMiB, long SizeMiB, string Directory ) : WorkerNotice
{
    public override string Format( UiText text ) => text.Workers.SessionStorageWarning( ThresholdMiB, SizeMiB, Directory );
}

public sealed record SessionShapesOverLimitNotice( int Limit, int Shapes ) : WorkerNotice
{
    public override string Format( UiText text ) => text.Workers.SessionShapesOverLimit( Limit, Shapes );
}
