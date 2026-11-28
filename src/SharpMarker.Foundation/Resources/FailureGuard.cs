namespace SharpMarker.Foundation;

/// <summary>
/// Disposes a resource unless <see cref="Keep"/> hands it on: the step that cleans up when setting something up fails, without a catch that
/// rethrows. A class, so every reference to a guard is the same guard: keeping it through one keeps it for all. The resource is taken out
/// atomically, so it is disposed at most once even when two threads dispose the guard. Declare it with <c>using var</c>, which also works
/// across an <c>await</c>.
/// <para>
/// <see cref="Keep"/> belongs to the code that set the resource up, on its own thread and before it hands the resource on. A guard is not a
/// hand-off between threads: if another thread disposes it at the same moment, that thread may already hold the resource and dispose it
/// after <see cref="Keep"/> has returned.
/// </para>
/// </summary>
public sealed class FailureGuard<T>( T? resource ) : IDisposable where T : class, IDisposable
{
    private T? _resource = resource;

    /// <summary>The setup succeeded: the resource is handed on, and disposing the guard leaves it alone.</summary>
    public void Keep( ) => Volatile.Write( ref _resource, null );

    public void Dispose( ) => Interlocked
        .Exchange( ref _resource, null )
        ?.Dispose( );
}
