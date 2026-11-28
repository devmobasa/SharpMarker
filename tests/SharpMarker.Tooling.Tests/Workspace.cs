namespace SharpMarker.Tooling.Tests;

internal sealed class Workspace : IDisposable
{
    internal string Root { get; } = Directory.CreateTempSubdirectory( "smtool-proof-" ).FullName;

    internal static string Repository
    {
        get
        {
            var directory = new DirectoryInfo( AppContext.BaseDirectory );
            while ( directory is not null && !File.Exists( Path.Combine( directory.FullName, "SharpMarker.slnx" ) ) )
            {
                directory = directory.Parent;
            }

            return directory?.FullName ?? throw new DirectoryNotFoundException( "Cannot locate the source checkout." );
        }
    }

    internal string Write( string name, string content )
    {
        var path = Path.Combine( Root, name );
        Directory.CreateDirectory( Path.GetDirectoryName( path )! );
        File.WriteAllText( path, content );

        return path;
    }

    public void Dispose( ) => Directory.Delete( Root, recursive: true );
}
