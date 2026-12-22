using Avalonia.Automation;
using Avalonia.Controls;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>The words of a theme's card, which show and say when the theme is the one in use.</summary>
internal static class ThemeCard
{
    internal static void ShowCaption( Button card, TextBlock caption, UiTheme theme, bool inUse, InterfaceText text )
    {
        caption.Text = Caption( theme, text );
        if ( inUse )
        {
            caption.Text += $" · {text.InUse}";
        }

        AutomationProperties.SetName( card, caption.Text );
    }

    private static string Caption( UiTheme theme, InterfaceText text ) => theme switch
    {
        UiTheme.Dark => text.Dark,
        UiTheme.Light => text.Light,
        _ => text.Auto
    };
}
