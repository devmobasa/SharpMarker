using System.Text.Json;

namespace SharpMarker.Services.Tests;

public sealed class RemoteCommandProtocolTests
{
    [Fact]
    public void TheCallForAPendingQuestionStaysOutOfTheRequestOnTheWire( )
    {
        var request = new RemoteCommandRequest( RemoteRequestKind.Question, Wait: true, Question: new( "Which button?" ) )
        {
            QuestionAccepted = static ( ) => { }
        };

        const string expected = """{"kind":3,"command":null,"value":null,"origin":0,"clientTime":0,"wait":true,"language":null,"question":""" +
                                """{"text":"Which button?","target":0,"timeoutSeconds":120}}""";

        var sent = JsonSerializer.Serialize( request, RemoteCommandJson.Default.RemoteCommandRequest );

        Assert.Equal( expected, sent );
    }
}
