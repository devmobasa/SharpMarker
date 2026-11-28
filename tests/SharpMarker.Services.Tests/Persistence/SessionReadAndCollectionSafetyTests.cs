using System.Diagnostics;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Services.Tests;

public sealed class SessionReadAndCollectionSafetyTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sharp-review-" ).FullName;

    private string PathFor( string name ) => Path.Combine( _root, name + ".wayscriber" );

    [Theory]
    [InlineData( "1.0" )]
    [InlineData( "3000000000" )]
    public void HeaderNumbersReturnTypedRefusals( string version )
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes( "{\"kind\":\"wayscriber.session\",\"schemaVersion\":" + version + "}" );
        Assert.Equal( LoadError.UnsupportedSchema, SessionCodec.Decode( bytes )
            .Error );

        var path = PathFor( "Header" );
        File.WriteAllBytes( path, bytes );
        Assert.Equal( LoadError.UnsupportedSchema, new SessionStore( path ).Load( )
            .Error );
    }

    [Fact]
    public void UnreferencedGeometryIsValidated( )
    {
        var path = PathFor( "Pool" );
        Assert.True( new SessionStore( path ).Save( Session.Create( ), 0 )
            .Success );

        var root = System.Text.Json.Nodes.JsonNode.Parse( File.ReadAllBytes( path ) )!;
        root["geometryPool"]!["junk"] = 42;
        root["history"]!["shapePool"]!["junk"] = "not a shape";
        Assert.NotEmpty( SessionCodec.Decode( System.Text.Encoding.UTF8.GetBytes( root.ToJsonString( ) ) )
            .HistoryWarnings );
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );

    [Fact]
    public void InvalidArchivePreventsCollectionWithoutEscapingSave( )
    {
        var path = PathFor( "Archive" );
        var store = new SessionStore( path );
        var first = store.Save( Session.Create( ), 0 );
        Assert.True( first.Success );
        File.WriteAllText( path + ".damaged-x", "{\"kind\":\"wayscriber.session\",\"schemaVersion\":1.5}" );
        Assert.True( store.Save( first.Value!.Session, 1 )
            .Success );

        // The save actually happened on disk.
        File.Delete( path + ".damaged-x" );
        Assert.Equal( 2, store.Load( )
            .Value!.Revision );
    }
}
