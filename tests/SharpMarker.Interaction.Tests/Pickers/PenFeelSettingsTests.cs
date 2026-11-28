using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>The settings behind Pen feel: smoothing that survives unrelated config reloads, and presets that keep the tools' settings.</summary>
public sealed class PenFeelSettingsTests
{
    [Fact]
    public void ANewSessionSmoothsAtMediumAsInWayscriber( )
    {
        Assert.Equal( 3, new DrawingConfig( ).SmoothingPasses );
        Assert.Equal( 3, Scenario.Start( )
            .App.State.Session.Tools.SmoothingPasses );
    }

    /// <summary>Any config reload passed the config's smoothing to the session, so saving an unrelated setting reset the pens.</summary>
    [Fact]
    public void AConfigReloadKeepsTheSessionsSmoothingUntilTheSettingItselfChanges( )
    {
        var session = Session.Create( );
        var s = Scenario.Start( session: session with { Tools = session.Tools with { SmoothingPasses = 0 } } );
        var config = s.App.State.Config;

        s.App.ApplyConfiguration( config with { Session = config.Session with { Save = !config.Session.Save } } );
        Assert.Equal( 0, s.App.State.Session.Tools.SmoothingPasses );

        s.App.ApplyConfiguration( s.App.State.Config with { Drawing = s.App.State.Config.Drawing with { SmoothingPasses = 5 } } );
        Assert.Equal( 5, s.App.State.Session.Tools.SmoothingPasses );
    }

    /// <summary>A preset sets colour, width and text; the arrow, polygon, redaction and last fill settings stay as they were.</summary>
    [Fact]
    public void ChoosingAStylePresetKeepsTheToolsOtherSettings( )
    {
        var session = Session.Create( );
        var tools = session.Tools with
        {
            CurrentTool = Tool.ShapePen,
            Arrow = new( ) { Numbered = true },
            Polygon = new( PolygonGeneratorKind.Triangle, 7 ),
            Redaction = new( ) { Mode = RedactionMode.Blur },
            LastFill = new( 1, 2, 3 ),
            SmoothingPasses = 5
        };

        var s = Scenario.Start( session: session with { Tools = tools } );

        s.Command( CommandNames.ChooseStylePreset, s.App.State.StyleLibrary.Presets[0].Id );

        var chosen = s.App.State.Session.Tools;
        Assert.Equal( s.App.State.StyleLibrary.Presets[0].Style.Stroke, chosen.StyleFor( Tool.Pen )
            .Stroke );

        Assert.Equal( tools.CurrentTool, chosen.CurrentTool );
        Assert.Equal( tools.Arrow, chosen.Arrow );
        Assert.Equal( tools.Polygon, chosen.Polygon );
        Assert.Equal( tools.Redaction, chosen.Redaction );
        Assert.Equal( tools.LastFill, chosen.LastFill );
        Assert.Equal( 5, chosen.SmoothingPasses );
    }
}
