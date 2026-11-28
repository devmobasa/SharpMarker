namespace SharpMarker.Tooling;

public sealed class TemporaryDirectory( string prefix = ProtocolNames.Smtool ) : IDisposable
{
    public string Root { get; } = Directory.CreateTempSubdirectory( prefix ).FullName;

    public void Dispose( ) => Directory.Delete( Root, recursive: true );
}
