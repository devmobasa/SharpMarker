namespace SharpMarker.App;

/// <summary>A message to the owner thread from a worker or a desktop source. The owner handles it once and disposes it after.</summary>
internal abstract record OwnerResult : IDisposable
{
    public virtual void Dispose( )
    {
    }
}
