using System.Text.Json;
using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed class QuestionMarkNumbersConfigTests
{
    [Fact]
    public void QuestionNumbersDefaultOnAndExplicitOffSurvivesSaving( )
    {
        var defaults = JsonSerializer.Deserialize( """{"daemon":{}}""", ConfigJson.Default.AppConfig );
        var disabled = JsonSerializer.Deserialize( """{"daemon":{"showQuestionMarkNumbers":false}}""", ConfigJson.Default.AppConfig );
        Assert.NotNull( defaults );
        Assert.NotNull( disabled );

        var saved = JsonSerializer.Serialize( disabled, ConfigJson.Default.AppConfig );
        var loaded = JsonSerializer.Deserialize( saved, ConfigJson.Default.AppConfig );

        Assert.True( defaults.Daemon.ShowQuestionMarkNumbers );
        Assert.NotNull( loaded );
        Assert.False( loaded.Daemon.ShowQuestionMarkNumbers );
    }
}
