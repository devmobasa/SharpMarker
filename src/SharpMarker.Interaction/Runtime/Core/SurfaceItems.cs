using System.Collections;

namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>
/// A read-only view of the surfaces in stack order. A <c>foreach</c> over it walks the list in place with the list's own enumerator, so the
/// passes every input, tick and frame make over the stack allocate nothing; changing the stack during one throws, as with any list.
/// </summary>
public sealed class SurfaceItems : IReadOnlyList<ISurface>
{
    private readonly List<ISurface> _surfaces;

    internal SurfaceItems( List<ISurface> surfaces ) => _surfaces = surfaces;

    public int Count => _surfaces.Count;

    public ISurface this[int index] => _surfaces[index];

    public List<ISurface>.Enumerator GetEnumerator( ) => _surfaces.GetEnumerator( );

    IEnumerator<ISurface> IEnumerable<ISurface>.GetEnumerator( ) => _surfaces.GetEnumerator( );

    IEnumerator IEnumerable.GetEnumerator( ) => _surfaces.GetEnumerator( );

    /// <summary>Copies the surfaces into <paramref name="target"/>, which must hold <see cref="Count"/> of them.</summary>
    internal void CopyTo( ISurface[] target ) => _surfaces.CopyTo( target );
}
