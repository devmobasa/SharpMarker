using SharpMarker.Config;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class ProfileLanguageReloadTests
{
    [Fact]
    public void LanguageReloadDeliversTheEnginesCursorCleanup( )
    {
        using var session = new PreviewSession( );
        var cursor = "";
        session.CursorRequested += shape => cursor = shape;
        session.Execute( CommandNames.PickScreenColor );
        Assert.NotEqual( "default", cursor );

        var writes = 0;
        session.SettingsChanged += _ => writes++;
        var preferences = PreviewPreferences.Defaults;
        var authored = preferences.Authored;
        authored = authored with { Ui = authored.Ui with { Language = UiLanguageNames.SimplifiedChinese } };
        session.ApplyPreferences( preferences with { Authored = authored } );

        Assert.Equal( "zh-CN", session.Controller.UiText.Language );
        Assert.Equal( "default", cursor );
        Assert.Equal( 0, writes );
    }
}
