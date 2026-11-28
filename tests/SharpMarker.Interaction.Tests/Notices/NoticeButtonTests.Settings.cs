using SharpMarker.Config;
using SharpMarker.Interaction.Notices;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class NoticeButtonTests
{
    [Fact]
    public void AChineseConfigurationConditionOffersTheLocalizedShortcutsAction( )
    {
        var s = Scenario.Start( uiText: UiText.SimplifiedChinese );
        s.App.ShowDecision( new( DecisionKind.Configuration, "config", new ConfigurationIssuesNotice( "config.json", 1,
            "keybindings.tool.pen", SettingsError.InvalidValue ), DecisionResolution.Shortcuts ) );

        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual visual && visual.Label == UiText.SimplifiedChinese.Feedback.Shortcuts );
        Assert.False( s.App.NoticeToastShown );
    }
}
