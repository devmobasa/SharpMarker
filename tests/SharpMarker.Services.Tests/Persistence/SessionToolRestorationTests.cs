using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

public sealed class SessionToolRestorationTests
{
    [Fact]
    public void RestoredToolsSurviveCodecAndControllerStartup( )
    {
        var original = Session.Create( );
        original = original with
        {
            Tools =
            original.Tools.WithStyle( Tool.Pen, original.Tools.StyleFor( Tool.Pen ) with { Stroke = new( 1, 2, 3 ), Width = 19, Opacity = 0.4f } ) with
            {
                CurrentTool = Tool.Arrow,
                Text = new( "Serif", 37, 600, true ),
                SmoothingPasses = 3
            }
        };

        var restored = SessionCodec.Decode( SessionCodec.Encode( original, 0, "Restore.assets", DateTimeOffset.UnixEpoch ) );
        Assert.True( restored.Success );
        var app = Scenario.Start( session: restored.Value!.Session );
        Assert.Equal( original.Tools.CurrentTool, app.Session.Tools.CurrentTool );
        Assert.Equal( original.Tools.Text, app.Session.Tools.Text );
        Assert.Equal( original.Tools.SmoothingPasses, app.Session.Tools.SmoothingPasses );
        Assert.All( original.Tools.Styles, pair => Assert.Equal( pair.Value, app.Session.Tools.Styles[pair.Key] ) );
    }

    [Fact]
    public void ANewSessionTakesConfiguredTools( )
    {
        var config = new AppConfig( );
        config = config with { Drawing = config.Drawing with { DefaultThickness = 17, FontSize = 34 } };
        var app = Scenario.Start( config );
        Assert.Equal( 17, app.Session.Tools.StyleFor( Tool.Pen )
            .Width );

        Assert.Equal( 34, app.Session.Tools.Text.Size );
    }
}
