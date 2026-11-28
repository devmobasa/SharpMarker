using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed partial class DaemonControlTests
{
    [Fact]
    public void AnUnknownEffectDoesNotExposeItsEnglishTypeName( )
    {
        using var daemon = new Daemon( languages: ApplicationTestLanguages.Create( ) );
        daemon.ReloadLanguage( UiLanguageNames.SimplifiedChinese );
        daemon.Run( Outcome.With( new UntranslatedFeature( ) ) );
        Assert.DoesNotContain( "Untranslated Feature", daemon.Controller.State.Notices.Text, StringComparison.Ordinal );
        Assert.Equal( PseudoLocale.Expand( "This feature is not available yet" ), daemon.Controller.State.Notices.Text );
    }

    private sealed record UntranslatedFeature : Effect;
}
