using System.Security.Cryptography;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

internal sealed class SessionPathFixture
{
    internal static readonly string[] Kinds = ["normal", "normal-alias"];

    internal SessionPathFixture( string root, string kind )
    {
        ActualDirectory = Path.Combine( root, "normal" );
        Directory.CreateDirectory( ActualDirectory );

        DirectoryPath = kind == "normal-alias" ? Path.Combine( root, "alias" ) : ActualDirectory;
        if ( DirectoryPath != ActualDirectory )
        {
            Directory.CreateSymbolicLink( DirectoryPath, ActualDirectory );
        }
    }

    internal string ActualDirectory { get; }

    internal string DirectoryPath { get; }

    internal string Target => Path.Combine( DirectoryPath, "Selected.wayscriber" );

    internal string[] Snapshot( ) => Directory
        .EnumerateFileSystemEntries( ActualDirectory, "*", SearchOption.AllDirectories )
        .Select( path => Path.GetRelativePath( ActualDirectory, path ) +
                         (Directory.Exists( path ) ? "/" : ":" + Convert.ToHexStringLower( SHA256.HashData( File.ReadAllBytes( path ) ) )) )
        .Order( StringComparer.Ordinal )
        .ToArray( );

    internal static (Session Session, Dictionary<AssetId, byte[]> Assets) Drawing( )
    {
        var png = ScenePngBuilder.Padded( 256, 1 );
        var id = new AssetId( Convert.ToHexStringLower( SHA256.HashData( png ) ) );
        var drawing = Scenario
            .Start( )
            .Press( 600, 500 )
            .Move( 700, 530 )
            .Release( ).Session;

        var imported = ImageSceneEdits.Import( drawing, new( id, "image/png", 1, 1, png.Length ), "Picture", KindCatalog.Create( ) );
        Assert.True( imported.Success );

        return (imported.Value, new( ) { [id] = png });
    }

    /// <summary>A root and its backup at <paramref name="path"/>.</summary>
    internal static void Save( string path, Session session, IReadOnlyDictionary<AssetId, byte[]> assets )
    {
        Directory.CreateDirectory( Path.GetDirectoryName( path )! );
        using var store = new SessionStore( path );
        using var first = store.Save( session, 0, assets ).Value;

        Assert.NotNull( first );
        using var second = store.Save( session, first.Revision, assets ).Value;

        Assert.NotNull( second );
    }
}
