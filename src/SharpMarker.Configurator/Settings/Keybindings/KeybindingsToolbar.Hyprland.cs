using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using SharpMarker.Configurator.Model;
using SharpMarker.Services.Shortcuts;

namespace SharpMarker.Configurator;

/// <summary>
/// Inside Hyprland, the toolbar offers "Refresh Hyprland binds" and says when the binds could not be read; the "Taken by Hyprland" filter
/// shows while it lists a command or is the chosen filter. Elsewhere none of this shows.
/// </summary>
internal sealed partial class KeybindingsToolbar
{
    private int _takenCount;

    private readonly TextBlock _hyprlandStatus = new( )
    {
        Name = KeybindingNames.HyprlandStatus,
        FontSize = CompanionTheme.Type.Body.Size,
        Foreground = CompanionTheme.Brushes.Warning.Foreground,
        VerticalAlignment = VerticalAlignment.Center,
        TextWrapping = TextWrapping.Wrap,
        IsVisible = false
    };

    /// <summary>Reads Hyprland's binds again; the page decides what that does.</summary>
    internal Button HyprlandRefresh { get; } = Action( KeybindingNames.HyprlandRefresh, "", CompanionTheme.Kit.SecondaryButton );

    /// <summary>Shows the refresh action inside Hyprland, with a note when the binds could not be read.</summary>
    internal void ShowHyprland( HyprlandBindsReading reading )
    {
        HyprlandRefresh.IsVisible = reading.Status != HyprlandBindsStatus.NotHyprland;
        _hyprlandStatus.IsVisible = reading.Status == HyprlandBindsStatus.Unavailable;
        ToolTip.SetTip( _hyprlandStatus, reading.Problem );
    }

    private void AddHyprlandActions( )
    {
        HyprlandRefresh.Content = _text.Keybindings.RefreshHyprland;
        HyprlandRefresh.IsVisible = false;
        ToolTip.SetTip( HyprlandRefresh, _text.Keybindings.RefreshHyprlandTip );
        AutomationProperties.SetName( HyprlandRefresh, _text.Keybindings.RefreshHyprland );
        _hyprlandStatus.Text = _text.Keybindings.HyprlandUnreadable;
        _actionRow.Children.Add( HyprlandRefresh );
        _actionRow.Children.Add( _hyprlandStatus );
    }

    /// <summary>The filter shows while Hyprland takes a shortcut or while it is chosen, so choosing it never hides it under the pointer.</summary>
    private void ShowTakenSegment( )
    {
        _segments[KeybindingFilter.TakenByHyprland].IsVisible = _takenCount > 0 || Filter == KeybindingFilter.TakenByHyprland;
    }

    private static IBrush CountBrush( KeybindingFilter filter, int count )
    {
        if ( filter is KeybindingFilter.Conflicts or KeybindingFilter.TakenByHyprland && count > 0 )
        {
            return CompanionTheme.Brushes.Warning.Foreground;
        }

        return CompanionTheme.Brushes.TextFaint;
    }
}
