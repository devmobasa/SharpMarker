using System.Collections;

namespace SharpMarker.Platform.Wayland;

/// <summary>The toolbar host followed by its mirrors, without allocating for steady owner-thread enumeration.</summary>
internal readonly struct MonitorHosts( OverlayHost toolbar, IReadOnlyList<OverlayHost> mirrors ) : IEnumerable<OverlayHost>
{
    public Enumerator GetEnumerator( ) => new( toolbar, mirrors );

    IEnumerator<OverlayHost> IEnumerable<OverlayHost>.GetEnumerator( ) => GetEnumerator( );

    IEnumerator IEnumerable.GetEnumerator( ) => GetEnumerator( );

    internal struct Enumerator( OverlayHost toolbar, IReadOnlyList<OverlayHost> mirrors ) : IEnumerator<OverlayHost>
    {
        private int _index = -1;

        public OverlayHost Current => _index == 0 ? toolbar : mirrors[_index - 1];

        object IEnumerator.Current => Current;

        public bool MoveNext( ) => ++_index <= mirrors.Count;

        public void Reset( ) => _index = -1;

        public void Dispose( )
        {
        }
    }
}
