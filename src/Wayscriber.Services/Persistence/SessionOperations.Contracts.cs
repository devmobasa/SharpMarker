using Wayscriber.Config.Storage;
using Wayscriber.Domain;

namespace Wayscriber.Services.Persistence;

public enum SessionOperationError
{
    DestinationExists, SourceChanged, Locked, SavedNotFlushed, SaveFailed, LoadFailed, InvalidName, Io
}

public sealed record ActiveSession( string Path, StoredSession Value );
