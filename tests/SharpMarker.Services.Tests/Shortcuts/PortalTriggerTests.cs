using SharpMarker.Services.Shortcuts;

namespace SharpMarker.Services.Tests;

public sealed class PortalTriggerTests
{
    [Theory]
    [InlineData( "<Ctrl><Shift>g", "CTRL+SHIFT+g" )]
    [InlineData( "<Super>g", "LOGO+g" )]
    [InlineData( "<cTl><sHfT>G", "CTRL+SHIFT+g" )]
    [InlineData( "<Control><Alt>Return", "CTRL+ALT+Return" )]
    [InlineData( "<Primary><Mod1>space", "CTRL+ALT+space" )]
    [InlineData( "<Mod2><Mod4>F12", "NUM+LOGO+F12" )]
    [InlineData( "<Ctrl>plus", "CTRL+plus" )]
    [InlineData( "Ctrl+Shift+G", "CTRL+SHIFT+g" )]
    [InlineData( "Ctrl+0", "CTRL+0" )]
    [InlineData( "Control+Option+Enter", "CTRL+ALT+Return" )]
    [InlineData( "Alt+SPACE", "ALT+space" )]
    [InlineData( "Shift+f24", "SHIFT+F24" )]
    [InlineData( "Ctrl+PageUp", "CTRL+Page_Up" )]
    [InlineData( "Ctrl+ArrowLeft", "CTRL+Left" )]
    [InlineData( "Ctrl++", "CTRL+SHIFT+equal" )]
    [InlineData( "Ctrl+Plus", "CTRL+SHIFT+equal" )]
    [InlineData( "Ctrl+_", "CTRL+SHIFT+minus" )]
    [InlineData( "Ctrl+;", "CTRL+semicolon" )]
    [InlineData( "<Alt>XF86AudioMute", null )]
    [InlineData( "<Ctrl><Ctrl>g", "CTRL+g" )]
    [InlineData( "F6", "F6" )]
    [InlineData( "<Meta>g", null )]
    [InlineData( "<Hyper>g", null )]
    [InlineData( "<Mod3>g", null )]
    [InlineData( "<Mod5>g", null )]
    [InlineData( "<Release>g", null )]
    [InlineData( "not_a_keysym", null )]
    [InlineData( "<Ctrl>not a key", null )]
    [InlineData( "<Ctrl>g+q", null )]
    [InlineData( "<Bogus>g", null )]
    [InlineData( "<Ctrl", null )]
    [InlineData( "Ctrl+Shift", null )]
    [InlineData( "Ctrl+MouseBack", null )]
    [InlineData( "", null )]
    public void PreferencesBecomeXdgTriggersOrAreRefused( string input, string? expected ) =>
        Assert.Equal( expected, PortalTrigger.Convert( input ) );
}
