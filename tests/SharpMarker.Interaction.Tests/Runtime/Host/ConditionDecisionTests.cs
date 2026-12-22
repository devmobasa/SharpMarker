using SharpMarker.Config;
using SharpMarker.Interaction.Notices;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ConditionDecisionTests
{
    [Fact]
    public void ConfigurationAndStyleCardsUseWordsWhileTheirDiagnosticsKeepErrorCodes( )
    {
        SharpMarker.Interaction.Operations.WorkerNotice[] notices =
        [
            new ConfigurationIssuesNotice( "config.json", 1, "drawing.defaultThickness", SettingsError.Io ),
            new ConfigurationFileNotice( "config.json", SettingsError.Io, true ),
            new StyleLibraryFailureNotice( "styles.json", StyleFailureCause.Reload, SettingsError.Io )
        ];
        foreach ( var notice in notices )
        {
            Assert.Contains( "could not read or write the file", notice.Format( UiText.English ), StringComparison.Ordinal );
            Assert.DoesNotContain( "Io", notice.Format( UiText.English ), StringComparison.Ordinal );
            Assert.Contains( "Io", notice.Diagnostic, StringComparison.Ordinal );
        }
    }

    [Theory]
    [InlineData( DecisionKind.Configuration, "drawing", "defaultThickness" )]
    [InlineData( DecisionKind.SessionSave, "session", "maxFileSizeMb" )]
    [InlineData( DecisionKind.InterfaceFont, "ui", "language" )]
    public void SettingsActionsKeepTheirConditionAndOpenTheExactField( DecisionKind kind, string section, string key )
    {
        var s = Scenario.Start( );
        var current = true;
        var condition = new DecisionCondition( kind, "identity", new ConfigurationIssuesNotice( "config.json", 2, section + "." + key,
            SettingsError.InvalidValue ), DecisionResolution.Settings, new( section, key ) );
        s.App.ShowDecision( condition, ( ) => current );

        Assert.Contains( "invalid values: 2", s.DisplayText( ), StringComparison.Ordinal );
        Assert.False( s.App.NoticeToastShown );
        s.Advance( 60000 );
        DocumentDecisionTests.Click( s, "Settings" );
        var launch = Assert.Single( s.Effects.OfType<LaunchConfigurator>( ) );

        Assert.Equal( section, launch.Section );
        Assert.Equal( section + "." + key, launch.Field?.ToString( ) );
        Assert.Contains( "recoveries", s.Surfaces );
        current = false;
        s.Advance( 1 );

        Assert.DoesNotContain( "recoveries", s.Surfaces );
    }

    [Theory]
    [InlineData( DecisionKind.Configuration )]
    [InlineData( DecisionKind.SettingsWrite )]
    [InlineData( DecisionKind.SessionSave )]
    [InlineData( DecisionKind.SessionStorage )]
    [InlineData( DecisionKind.SessionBackup )]
    [InlineData( DecisionKind.SessionUnopened )]
    [InlineData( DecisionKind.StyleLibrary )]
    public void EveryOwnedConditionRebuildsItsTextWithoutLosingLater( DecisionKind kind )
    {
        var s = Scenario.Start( );
        s.App.ShowDecision( new( kind, "same", new StorageDecisionNotice( 700, 512 ), DecisionResolution.Sessions ) );
        DocumentDecisionTests.Click( s, "Later" );
        s.App.ApplyConfiguration( s.App.State.Config, UiText.SimplifiedChinese );

        Assert.DoesNotContain( "recoveries", s.Surfaces );
        s.Command( CommandNames.ShowWaitingMessages );

        Assert.Contains( "700", s.DisplayText( ), StringComparison.Ordinal );
        Assert.Contains( "打开会话", s.DisplayText( ), StringComparison.Ordinal );
        Assert.DoesNotContain( "Open sessions", s.DisplayText( ), StringComparison.Ordinal );
        s.App.RemoveDecision( kind );
        Assert.DoesNotContain( "recoveries", s.Surfaces );
    }

    [Theory]
    [InlineData( DecisionResolution.Presets, "Edit", "presets" )]
    [InlineData( DecisionResolution.Shortcuts, "Shortcuts", "keybindings" )]
    public void ExistingSettingsCommandsOpenTheirOwnSection( DecisionResolution resolution, string label, string section )
    {
        var s = Scenario.Start( );
        s.App.ShowDecision( new( DecisionKind.StyleLibrary, "styles", new StyleLibraryFailureNotice( "styles.json", StyleFailureCause.Restore,
            SettingsError.InvalidJson ), resolution ) );
        DocumentDecisionTests.Click( s, label );

        Assert.Equal( section, Assert.Single( s.Effects.OfType<LaunchConfigurator>( ) ).Section );
        Assert.Contains( "recoveries", s.Surfaces );
    }
}
