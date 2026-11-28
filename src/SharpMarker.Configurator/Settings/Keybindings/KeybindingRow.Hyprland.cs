using System.Collections.Immutable;
using Avalonia.Automation;
using Avalonia.Controls;
using SharpMarker.Services.Shortcuts;

namespace SharpMarker.Configurator;

internal sealed partial class KeybindingRow
{
    private ImmutableArray<HyprlandTakenKey> _hyprland = [];

    /// <summary>
    /// The badge that names the Hyprland bind taking one of the row's shortcuts: a warning when a foreign bind takes it, a quiet note when the
    /// bind runs Wayscriber itself. Its tooltip and accessible name describe every such bind in full.
    /// </summary>
    internal Border Hyprland { get; } = new( ) { IsVisible = false };

    /// <summary>Shows the binds that take the row's shortcuts first, or hides the badge when there are none.</summary>
    internal void ShowHyprland( ImmutableArray<HyprlandTakenKey> keys )
    {
        if ( _hyprland.SequenceEqual( keys ) )
        {
            return;
        }

        _hyprland = keys;
        Hyprland.IsVisible = !keys.IsEmpty;
        Hyprland.Child = keys.IsEmpty ? null : HyprlandBadge( keys );
        ToolTip.SetTip( Hyprland, keys.IsEmpty ? null : HyprlandTip( keys ) );
        AutomationProperties.SetName( Hyprland, string.Join( ' ', keys.Select( HyprlandSentence ) ) );
    }

    private Border HyprlandBadge( ImmutableArray<HyprlandTakenKey> keys )
    {
        var foreign = keys.FirstOrDefault( key => !key.Yours );
        if ( foreign is not null )
        {
            var warning = CompanionTheme.Brushes.Warning.Foreground;

            return SettingsLayout.Badge( _text.HyprlandBadge( foreign.Bind.Action ), warning, CompanionTheme.Brushes.Warning.Fill, WarningMark( warning ) );
        }

        return SettingsLayout.Badge( _text.HyprlandBadge( keys[0].Bind.Action ), CompanionTheme.Brushes.TextMuted, CompanionTheme.Brushes.BorderMuted );
    }

    /// <summary>For each bind, what it takes and does, then what Hyprland runs when that differs from its description.</summary>
    private string HyprlandTip( ImmutableArray<HyprlandTakenKey> keys ) => string.Join( '\n', keys.SelectMany( HyprlandLines ) );

    private IEnumerable<string> HyprlandLines( HyprlandTakenKey key )
    {
        yield return HyprlandSentence( key );
        if ( key.Bind.Action != key.Bind.Command )
        {
            yield return _text.HyprlandRuns( key.Bind.Command );
        }
    }

    private string HyprlandSentence( HyprlandTakenKey key ) =>
        key.Yours ? _text.HyprlandYours( key.Label, key.Bind.Action ) : _text.HyprlandTaken( key.Label, key.Bind.Action );
}
