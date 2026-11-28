using SharpMarker.Config;
using SharpMarker.Services.Persistence;
using SharpMarker.Services.Shortcuts;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed partial class DaemonControlTests
{
    [Fact]
    public void ALanguageChosenInTheOverlayShowsAtOnceAndKeepsTheOtherSettings( )
    {
        using var daemon = new Daemon( languages: ApplicationTestLanguages.Create( ) );
        var overlay = daemon.Controller.State.Config.Overlay with { PaletteScale = 2 };
        var config = daemon.Controller.State.Config with { Overlay = overlay };

        daemon.Run( Outcome.With( new ChangeInterfaceLanguage( config with { Ui = config.Ui with { Language = UiLanguageNames.SimplifiedChinese } } ) ) );

        Assert.Equal( "zh-CN", daemon.Controller.UiText.Language );
        Assert.Equal( 2, daemon.Controller.State.Config.Overlay.PaletteScale );
    }

    [Fact]
    public void ASessionResultUsesTheNewLanguageAndReloadResolvesTheDaemonsLanguageAgain( )
    {
        using var daemon = new Daemon( languages: ApplicationTestLanguages.Create( ) );
        daemon.Controller.Tell( "Existing notice" );
        daemon.ReloadLanguage( UiLanguageNames.SimplifiedChinese );
        Assert.Equal( "Existing notice", daemon.Controller.State.Notices.Text );
        CompleteSession( daemon, new( null, SessionOperationError.Io ), SessionFileAction.Open );
        var notice = daemon.Controller.State.Notices.Text;
        Assert.NotNull( notice );
        Assert.Contains( PseudoLocale.Expand( "could not read or write session files" ), notice, StringComparison.Ordinal );
        Assert.DoesNotContain( "Session operation failed", notice, StringComparison.Ordinal );
        var selected = ApplicationTestLanguages.Create( ).Resolve( UiLanguageNames.SimplifiedChinese ).Text;
        var settings = selected.Settings;
        Assert.Equal( Enum.GetValues<SettingsWriteKind>( ).Order( ), settings.Names.Keys.Order( ) );
        var failures = selected.Sessions;
        Assert.Equal( Enum.GetValues<LoadError>( ).Order( ), failures.LoadErrors.Keys.Order( ) );
        Assert.Equal( Enum.GetValues<SaveError>( ).Order( ), failures.SaveErrors.Keys.Order( ) );
        Assert.Equal( Enum.GetValues<SessionOperationError>( ).Order( ), failures.OperationErrors.Keys.Order( ) );
        daemon.ReloadLanguage( UiLanguageNames.English );
        Assert.Equal( "en", daemon.Controller.UiText.Language );
        Assert.Equal( notice, daemon.Controller.State.Notices.Text );
    }

    [Fact]
    public void PlatformReportsResolveTheCurrentLanguageAndPreserveMonitorNames( )
    {
        var s = Scenario.Start( );
        s.App.ApplyConfiguration( s.App.State.Config, PseudoLocale.Text );
        foreach ( var kind in Enum.GetValues<PlatformNoticeId>( ) )
        {
            s.App.ReportPlatformNotice( kind );
            Assert.StartsWith( "[!!", s.App.State.Notices.Text, StringComparison.Ordinal );
        }

        s.App.ReportOutputMoved( "DP-1 语言" );
        Assert.Equal( "[!! Movëd to DP-1 语言 !!]", s.App.State.Notices.Text );
        Assert.Equal( "[!! Output 42 !!]", s.App.OutputDisplayName( 42 ) );
    }

    [Fact]
    public void ASettingsWriteUsesTheReloadedDaemonLanguage( )
    {
        using var daemon = new Daemon( languages: ApplicationTestLanguages.Create( ) );
        daemon.ReloadLanguage( UiLanguageNames.SimplifiedChinese );
        daemon.Handle( new SettingWritten( SettingsWriteKind.StyleLibrary, new( SettingsError.Io ) ) );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        var notice = DecisionMessage( daemon );
        Assert.Contains( PseudoLocale.Expand( "Style library" ), notice, StringComparison.Ordinal );
        Assert.DoesNotContain( "Style library", notice, StringComparison.Ordinal );
        Assert.Contains( PseudoLocale.Expand( "could not read or write the file" ), notice, StringComparison.Ordinal );
    }
}
