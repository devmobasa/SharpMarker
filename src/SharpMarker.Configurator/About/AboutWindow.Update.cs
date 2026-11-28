using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;

namespace SharpMarker.Configurator;

/// <summary>
/// "Update available" in About, as Wayscriber's About shows a newer release: the owner's update check found it, and the button opens its
/// page. The window itself still makes no network check.
/// </summary>
public sealed partial class AboutWindow
{
    private Button UpdateButton( AboutUpdate update )
    {
        var button = new Button
        {
            Name = AboutNames.Update,
            Theme = CompanionTheme.Kit.SecondaryButton,
            Content = _text.About.UpdateAvailable( update.Version ),
            Height = 4.5 * CompanionTheme.Unit,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center
        };

        ToolTip.SetTip( button, _text.About.OpenReleasePage );
        AutomationProperties.SetHelpText( button, _text.About.OpenReleasePage );
        button.Click += async ( _, _ ) => await OpenReleasePageAsync( update.Page );

        return button;
    }

    /// <summary>Opens the release page; a successful retry clears its failure under the card, leaving a copy failure visible.</summary>
    internal Task<bool> OpenReleasePageAsync( Uri page ) => OpenPageAsync( page, _text.About.ReleasePageFailure );
}
