using SharpMarker.Config.Storage;
using SharpMarker.Domain;

namespace SharpMarker.Services.Persistence;

public enum SessionOperationError
{
    DestinationExists, SourceChanged, Locked, SavedNotFlushed, SaveFailed, LoadFailed, InvalidName, Io
}

public sealed record ActiveSession( string Path, StoredSession Value );
