using System.Text.Json;
using SharpMarker.App;
using SharpMarker.Services;

namespace SharpMarker.App.Tests;

public sealed class RemoteReplyTextTests
{
    private const string Label = "中文\npage\u001b\t\u2028";

    private const string EscapedLabel = @"中文\npage\u001b\t\u2028";

    [Fact]
    public void StatusEscapesPageLabelsInTextAndPreservesThemInJson( )
    {
        using var output = new StringWriter( );
        using var jsonOutput = new StringWriter( );
        var status = new StatusReport( "daemon", true, "draw", "idle", "pen", "#000000", 2,
            new( "overlay", "Overlay" ), new( "page", Label ), "/session", 1, 2, "1", "/config", "/log", "/socket", true )
        {
            Capabilities = new( true, true, true, true )
        };
        var text = CliText.For( "en" );

        StatusCommand.Write( LaunchOptions.Parse( ["--status"] ), output, text, status );
        StatusCommand.Write( LaunchOptions.Parse( ["--status", "--json"] ), jsonOutput, text, status );

        Assert.Contains( EscapedLabel, output.ToString( ) );
        using var json = JsonDocument.Parse( jsonOutput.ToString( ) );
        Assert.Equal( Label, json.RootElement.GetProperty( "page" ).GetProperty( "label" ).GetString( ) );
    }

    [Fact]
    public void AmbiguousTargetEscapesMessageAndCandidatesInTextAndPreservesThemInJson( )
    {
        using var output = new StringWriter( );
        using var errors = new StringWriter( );
        var reply = new RemoteCommandReply( RemoteReplyCode.MatchedSeveral, Label, [new( "page", Label )] );

        RemoteCommands.WriteReply( false, output, errors, reply, Label );
        RemoteCommands.WriteReply( true, output, errors, reply, Label );

        Assert.Equal( [EscapedLabel, $"  page\t{EscapedLabel}"], errors.ToString( ).Split( Environment.NewLine, StringSplitOptions.RemoveEmptyEntries ) );
        using var json = JsonDocument.Parse( output.ToString( ) );
        Assert.Equal( Label, json.RootElement.GetProperty( "message" ).GetString( ) );
        Assert.Equal( Label, json.RootElement.GetProperty( "candidates" )[0].GetProperty( "label" ).GetString( ) );
    }
}
