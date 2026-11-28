using System.Text.Json.Nodes;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

public sealed class StickyNotePersistenceTests
{
    [Fact]
    public void ANoteRoundTripsAndUndoAfterRestoreRemovesItInOneStep( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterStickyNoteMode )
            .Press( 150, 220 )
            .Release( )
            .Text( "Remember\nthis" )
            .Key( TestKeys.Escape );

        var placed = Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) );
        var bytes = SessionCodec.Encode( s.Session, 1, "Notes.assets", DateTimeOffset.UnixEpoch );
        Assert.Equal( 2, JsonNode.Parse( bytes )!["schemaVersion"]!.GetValue<int>( ) );

        var restored = SessionCodec.Decode( bytes );
        Assert.True( restored.Success );
        var note = Assert.IsType<TextShape>( Assert.Single( restored.Value!.Session.Document.Scenes[0].Shapes ) );
        Assert.Equal( placed, note );
        Assert.Equal( new Rgba( 255, 240, 140 ), note.TextStyle.Background );
        Assert.Equal( 220, note.WrapWidth );

        var reopened = Scenario
            .Start( session: restored.Value.Session )
            .Command( CommandNames.Undo );

        Assert.Empty( reopened.Scene.Shapes );
        reopened.Command( CommandNames.Redo );
        Assert.Equal( placed, Assert.Single( reopened.Scene.Shapes ) );
    }

    [Fact]
    public void ANoteUsesOnlyPlainTextFieldsAndArmedNoteModeSavesAsTheTextTool( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterStickyNoteMode )
            .Press( 150, 220 )
            .Release( )
            .Text( "Note" )
            .Key( TestKeys.Escape )
            .Command( CommandNames.NoteColorPurple );

        Assert.True( s.App.State.StickyNoteArmed );
        var armed = Encode( s.Session );

        s.Command( CommandNames.EnterTextMode );
        Assert.False( s.App.State.StickyNoteArmed );
        Assert.Equal( Tool.Text, s.Session.Tools.CurrentTool );
        Assert.Equal( Encode( s.Session )["tools"]!.ToJsonString( ), armed["tools"]!.ToJsonString( ) );

        var plain = Encode( Scenario
            .Start( )
            .Command( CommandNames.EnterTextMode )
            .Press( 150, 220 )
            .Release( )
            .Text( "Plain" )
            .Key( TestKeys.Escape )
            .Session );

        Assert.Equal( Keys( Shape( plain ) ), Keys( Shape( armed ) ) );
        Assert.Equal( Keys( Geometry( plain ) ), Keys( Geometry( armed ) ) );
        Assert.Equal( Keys( Geometry( plain )["textStyle"]! ), Keys( Geometry( armed )["textStyle"]! ) );

        var restored = SessionCodec.Decode( System.Text.Encoding.UTF8.GetBytes( armed.ToJsonString( ) ) );
        Assert.True( restored.Success );
        var reopened = Scenario.Start( session: restored.Value!.Session );
        Assert.Equal( Tool.Text, reopened.Session.Tools.CurrentTool );
        Assert.False( reopened.App.State.StickyNoteArmed );
        Assert.Equal( new Rgba( 255, 240, 140 ), reopened.App.State.NextNoteColor );
    }

    private static JsonNode Encode( Session session ) =>
        JsonNode.Parse( SessionCodec.Encode( session, 1, "Notes.assets", DateTimeOffset.UnixEpoch ) )!;

    private static JsonNode Shape( JsonNode root ) => root["document"]!["scenes"]![0]!["shapes"]![0]!;

    private static JsonNode Geometry( JsonNode root ) => root["geometryPool"]![Shape( root )["geometry"]!.GetValue<string>( )]!;

    private static string[] Keys( JsonNode node ) =>
    [
        .. node
            .AsObject( )
            .Select( pair => pair.Key )
            .Order( StringComparer.Ordinal )
    ];
}
