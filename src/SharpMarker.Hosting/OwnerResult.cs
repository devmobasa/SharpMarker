namespace SharpMarker.Hosting;

/// <summary>A message to the owner thread from a worker or a desktop source. The owner handles it once and disposes it after.</summary>
public abstract record OwnerResult : IDisposable
{
    public virtual void Dispose( )
    {
    }
}
