using System.Net.Sockets;

namespace SharpMarker.TestSupport;

/// <summary>Owns the private socket directory and the serving thread, including failed setup.</summary>
internal sealed class FakeWaylandListener : IDisposable
{
    private const int ConnectionBacklog = 1;

    private const int ShutdownWaitSeconds = 5;

    private readonly DirectoryInfo _directory;

    private readonly Socket _listener;

    private readonly ManualResetEventSlim _hungUp = new( );

    private Thread? _thread;

    internal FakeWaylandListener( DirectoryInfo directory, string socketName )
    {
        _directory = directory;
        try
        {
            _listener = new( AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified );
            SocketPath = Path.Combine( directory.FullName, socketName );
            _listener.Bind( new UnixDomainSocketEndPoint( SocketPath ) );
            _listener.Listen( ConnectionBacklog );
        }
        catch
        {
            Dispose( );

            throw;
        }
    }

    internal string SocketPath { get; }

    internal Socket Socket => _listener;

    internal void Start( Action serve )
    {
        try
        {
            var thread = new Thread( serve.Invoke ) { IsBackground = true, Name = "Fake Wayland compositor" };
            thread.Start( );
            _thread = thread;
        }
        catch
        {
            Dispose( );

            throw;
        }
    }

    internal void SignalHangUp( ) => _hungUp.Set( );

    internal bool WaitForHangUp( TimeSpan limit ) => _hungUp.Wait( limit );

    public void Dispose( )
    {
        try
        {
            _listener?.Dispose( );
            _thread?.Join( TimeSpan.FromSeconds( ShutdownWaitSeconds ) );
            _hungUp.Dispose( );
        }
        finally
        {
            if ( Directory.Exists( _directory.FullName ) )
            {
                _directory.Delete( true );
            }
        }
    }
}
