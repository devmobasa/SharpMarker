namespace SharpMarker.Services.Persistence;

public sealed partial class SessionStore
{
    private byte[] RootForPublication( byte[] encoded, byte[]? restored ) => restored ?? SessionFileCodec.Pack( encoded, Policy );

    /// <summary>Keeps the exact saved root under the source lock before a clear that may need to roll back its move.</summary>
    internal byte[]? ReadRootForRestore( StoredSession state )
    {
        lock ( Gate )
        {
            using var lease = _operations.TryLock( Files.WriterLock );
            if ( lease is null )
            {
                return null;
            }

            return _roots.ReadPublished( state );
        }
    }
}
