namespace SharpMarker.Config.Storage;

/// <summary>An unfinished publication whose rollback failed; retains both failures and the folder needing attention.</summary>
public sealed class PublicationCleanupException : IOException
{
    public PublicationCleanupException( string folder, Exception publicationFailure, Exception cleanupFailure )
        : base( "Unfinished publication files could not be removed: " + folder + ": " + cleanupFailure.Message,
            new AggregateException( publicationFailure, cleanupFailure ) )
    {
        Folder = folder;
        CleanupFailure = cleanupFailure;
    }

    public string Folder { get; }

    public Exception CleanupFailure { get; }
}
