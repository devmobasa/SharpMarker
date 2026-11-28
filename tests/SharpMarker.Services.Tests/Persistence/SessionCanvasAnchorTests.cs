using System.Collections.Immutable;
using System.Text.Json.Nodes;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Services.Tests;

/// <summary>
/// A session shown across several monitors keeps where its canvas sits as schema 3; every other session stays schema 2 and writes no
/// anchor, so builds that read only schema 2 still read it.
/// </summary>
public sealed class SessionCanvasAnchorTests
{
    [Fact]
    public void ASessionShownAcrossMonitorsIsWrittenAsSchemaThreeWithItsAnchor( )
    {
        var session = Session.Create( ) with { CanvasAnchor = new Point2( -1920, 0 ) };

        var bytes = SessionCodec.Encode( session, 1, "Anchor.assets", DateTimeOffset.UnixEpoch );

        var json = JsonNode.Parse( bytes )!;
        Assert.Equal( 3, json["schemaVersion"]!.GetValue<int>( ) );
        Assert.Equal( -1920, json["canvasAnchor"]!["x"]!.GetValue<float>( ) );
        Assert.Equal( 0, json["canvasAnchor"]!["y"]!.GetValue<float>( ) );

        var loaded = SessionCodec.Decode( bytes );
        Assert.True( loaded.Success, loaded.Error?.ToString( ) );
        Assert.Equal( new Point2( -1920, 0 ), loaded.Value!.Session.CanvasAnchor );
        Assert.Equal( 3, loaded.SchemaVersion );
    }

    [Fact]
    public void ASessionWithoutAnAnchorStaysSchemaTwoAndWritesNoAnchor( )
    {
        var bytes = SessionCodec.Encode( Session.Create( ), 1, "Plain.assets", DateTimeOffset.UnixEpoch );

        var json = JsonNode.Parse( bytes )!.AsObject( );
        Assert.Equal( 2, json["schemaVersion"]!.GetValue<int>( ) );
        Assert.False( json.ContainsKey( "canvasAnchor" ) );
        Assert.Null( SessionCodec.Decode( bytes ).Value!.Session.CanvasAnchor );
    }

    [Fact]
    public void PagesKeptByMonitorsAreWrittenAsSchemaThreeWithoutAnAnchor( )
    {
        var page = new SceneId( Guid.Parse( "00000000-0000-7000-8000-000000000042" ) );
        var session = Session.Create( ) with { ViewPages = ImmutableDictionary<string, SceneId>.Empty.Add( "DP-1", page ) };

        var bytes = SessionCodec.Encode( session, 1, "Views.assets", DateTimeOffset.UnixEpoch );

        var json = JsonNode.Parse( bytes )!.AsObject( );
        Assert.Equal( 3, json["schemaVersion"]!.GetValue<int>( ) );
        Assert.False( json.ContainsKey( "canvasAnchor" ) );
        Assert.Equal( "00000000-0000-7000-8000-000000000042", json["viewPages"]!["DP-1"]!.GetValue<string>( ) );
        Assert.Equal( page, SessionCodec.Decode( bytes ).Value!.Session.ViewPages["DP-1"] );
    }
}
