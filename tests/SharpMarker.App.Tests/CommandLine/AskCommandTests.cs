using System.Text.Json;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Services;

namespace SharpMarker.App.Tests;

public sealed class AskCommandTests
{
    [Fact]
    public void AnAskWaitsByDefaultAndUsesTheExistingRemoteRequest( )
    {
        var options = LaunchOptions.Parse( ["--ask", "Which button?", "--region", "--timeout", "42", "--origin", "agent", "--json"] );
        var request = AskCommand.RequestFor( options );

        Assert.Equal( RemoteRequestKind.Question, request.Kind );
        Assert.True( request.Wait );
        Assert.Equal( "agent", CliOutput.Token( request.Origin ) );
        Assert.Equal( new RemoteQuestionSpec( "Which button?", QuestionTarget.Region, 42 ), request.Question );
        Assert.True( options.Json );
    }

    [Theory]
    [InlineData( "en", "Waiting for you to answer in Wayscriber…" )]
    [InlineData( "zh-CN", "正在等待你在 Wayscriber 中回答…" )]
    public void TheWaitingNoticeUsesTheRequestedLanguage( string language, string expected )
    {
        using var errors = new StringWriter( );
        var options = LaunchOptions.Parse( ["--ask", "Question", "--language", language] );

        AskCommand.WaitingNotice( options, errors )!( );

        Assert.Equal( expected + Environment.NewLine, errors.ToString( ) );
        Assert.True( AskCommand.RequestFor( options ).Question!.ReportPending );
    }

    [Theory]
    [InlineData( "--now", true )]
    [InlineData( "--json", false )]
    public void ImmediateAndJsonQuestionsDoNotRequestAWaitingNotice( string option, bool immediate )
    {
        using var errors = new StringWriter( );
        var options = LaunchOptions.Parse( ["--ask", "Question", option] );
        var request = AskCommand.RequestFor( options );

        Assert.Equal( immediate, request.Question!.Now );
        Assert.False( request.Question.ReportPending );
        Assert.Null( AskCommand.WaitingNotice( options, errors ) );
    }

    [Fact]
    public void MisspellingAskSuggestsItsFlag( )
    {
        var error = Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( ["--assk", "Question", "--language", "en"] ) );

        Assert.Contains( "Did you mean --ask?", error.Message, StringComparison.Ordinal );
    }

    [Theory]
    [InlineData( "--region", "--window" )]
    [InlineData( "--timeout", "0" )]
    [InlineData( "--timeout", "3601" )]
    [InlineData( "--do", "undo" )]
    [InlineData( "--toggle", "--wait" )]
    public void AnAskRejectsConflictingAndInvalidOptions( string option, string value )
    {
        Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( ["--ask", "Question", option, value] ) );
    }

    [Theory]
    [InlineData( "--region" )]
    [InlineData( "--window" )]
    [InlineData( "--now" )]
    [InlineData( "--timeout" )]
    public void QuestionOptionsRequireAQuestion( string option )
    {
        var args = option == "--timeout" ? new[] { option, "5" } : [option];

        Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( args ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ASavedBundleReturnsTheNumberedMarksAndItsImage( bool withUnnumbered )
    {
        var folder = Directory.CreateTempSubdirectory( "sm-ask-report-" );
        try
        {
            var manifest = Path.Combine( folder.FullName, "marks.json" );
            var marks = """{"formatVersion":1,"marks":[{"number":1,"kind":"rectangle","note":"wrong colour"}]}""";
            if ( withUnnumbered )
            {
                marks = """
                    {
                      "formatVersion": 1,
                      "marks": [{"number": 1, "kind": "rectangle", "note": "wrong colour"}],
                      "unnumbered": [{"kind": "line", "note": "emphasis"}]
                    }
                    """;
            }

            File.WriteAllText( manifest, marks );
            var image = Path.Combine( folder.FullName, "image.png" );
            var bundle = new SharpMarker.Services.Capture.CaptureBundle( folder.FullName, image, manifest, 1 );
            var data = JsonSerializer.SerializeToElement( bundle, CliJson.Default.CaptureBundle );
            using var output = new StringWriter( );
            using var errors = new StringWriter( );

            var exit = AskCommand.WriteReply( new( RemoteReplyCode.Done, Data: data ), LaunchOptions.Parse( ["--ask", "Question", "--json"] ), output, errors );

            using var json = JsonDocument.Parse( output.ToString( ) );
            Assert.Equal( 0, exit );
            Assert.Equal( folder.FullName, json.RootElement.GetProperty( "bundle" ).GetString( ) );
            Assert.Equal( image, json.RootElement.GetProperty( "image" ).GetString( ) );
            var mark = json.RootElement.GetProperty( "marks" )[0];
            Assert.Equal( 1, json.RootElement.GetProperty( "version" ).GetInt32( ) );
            Assert.Equal( 1, mark.GetProperty( "number" ).GetInt32( ) );
            Assert.Equal( "wrong colour", mark.GetProperty( "note" ).GetString( ) );
            Assert.Equal( withUnnumbered, json.RootElement.TryGetProperty( "unnumbered", out var unnumbered ) );

            if ( withUnnumbered )
            {
                Assert.Equal( "line", unnumbered[0].GetProperty( "kind" ).GetString( ) );
                Assert.Equal( "emphasis", unnumbered[0].GetProperty( "note" ).GetString( ) );
                Assert.False( unnumbered[0].TryGetProperty( "number", out _ ) );
            }
        }
        finally
        {
            folder.Delete( recursive: true );
        }
    }

    [Theory]
    [InlineData( RemoteReplyCode.Cancelled, "cancelled", true, 1 )]
    [InlineData( RemoteReplyCode.TimedOut, "timed-out", false, 1 )]
    [InlineData( RemoteReplyCode.RemoteControlDisabled, "remote-control-disabled", false, 1 )]
    [InlineData( RemoteReplyCode.QuestionBusy, "question-busy", false, 1 )]
    [InlineData( RemoteReplyCode.NotRunning, "not-running", false, 3 )]
    public void TerminalResultsCarryTheirOwnCodeAndTheBatchTwoExitStatus( RemoteReplyCode code, string token, bool cancelled, int status )
    {
        using var output = new StringWriter( );
        using var errors = new StringWriter( );

        var exit = AskCommand.WriteReply( new( code ), LaunchOptions.Parse( ["--ask", "Question", "--json"] ), output, errors );
        using var json = JsonDocument.Parse( output.ToString( ) );

        Assert.Equal( status, exit );
        Assert.Equal( token, json.RootElement.GetProperty( "code" ).GetString( ) );
        Assert.Equal( 1, json.RootElement.GetProperty( "version" ).GetInt32( ) );
        Assert.Equal( cancelled, json.RootElement.GetProperty( "cancelled" ).GetBoolean( ) );
        Assert.Equal( "", errors.ToString( ) );
    }
}
