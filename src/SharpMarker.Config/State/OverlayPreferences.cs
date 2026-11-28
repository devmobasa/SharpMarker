using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace SharpMarker.Config;

/// <summary>A runtime choice and the authored value against which it was made.</summary>
public sealed record RememberedValue<T>( T Seed, T Value );

/// <summary>Immutable, typed access to the overlay section of ui.json.</summary>
public sealed record OverlayPreferences
{
    public ImmutableDictionary<string, JsonElement> Values { get; init; } = ImmutableDictionary<string, JsonElement>.Empty;

    public T Get<T>( OverlayPreference<T> preference, AppConfig config ) where T : notnull => preference.Resolve( Values, config );

    public OverlayPreferences With<T>( OverlayPreference<T> preference, AppConfig config, T value ) where T : notnull =>
        this with { Values = preference.Set( Values, config, value ) };

    public OverlayPreferences Reconcile( AppConfig config )
    {
        var values = Values;
        foreach ( var entry in Values )
        {
            if ( !OverlayPreference.IsCurrent( entry.Key, entry.Value, config ) )
            {
                values = values.Remove( entry.Key );
            }
        }

        return ReferenceEquals( values, Values ) ? this : this with { Values = values };
    }
}

/// <summary>One typed entry per remembered setting; additional value types supply their generated JSON metadata.</summary>
public abstract class OverlayPreference
{
    private static readonly List<OverlayPreference> Entries = [];

    public static readonly OverlayPreference<bool> StatusBar = new BooleanPreference( LocalNames.StatusBar, config => config.Overlay.ShowStatusBar );

    public static readonly OverlayPreference<bool> FloatingBadge =
        new BooleanPreference( LocalNames.FloatingBadge, config => config.Overlay.ShowFloatingBadge );

    public static readonly OverlayPreference<bool> ZoomPill = new BooleanPreference( LocalNames.ZoomPill, config => config.Overlay.ShowZoomPill );

    public static readonly OverlayPreference<bool> ZoomOnlyWhenZoomed = new BooleanPreference( ZoomPillNames.OnlyWhenZoomedKey,
        config => config.Overlay.ZoomPillOnlyWhenZoomed );

    public static readonly OverlayPreference<bool> InputHud = new BooleanPreference( LocalNames.InputHud, config => config.InputHud.Enabled );

    public static readonly OverlayPreference<InputHudPosition> InputHudPosition = new( LocalNames.InputHudPosition,
        config => config.InputHud.Position, ConfigJson.Default.RememberedValueInputHudPosition, Enum.IsDefined );

    public static readonly OverlayPreference<ReplayFormat> ReplayFormat = new( LocalNames.ReplayFormat, _ => Config.ReplayFormat.Gif,
        ConfigJson.Default.RememberedValueReplayFormat, Enum.IsDefined );

    public static readonly OverlayPreference<ReplayRange> ReplayRange = new( LocalNames.ReplayRange, _ => Config.ReplayRange.Everything,
        ConfigJson.Default.RememberedValueReplayRange, Enum.IsDefined );

    public static readonly OverlayPreference<ReplayScope> ReplayScope = new( LocalNames.ReplayScope, _ => Config.ReplayScope.Page,
        ConfigJson.Default.RememberedValueReplayScope, Enum.IsDefined );

    public static readonly OverlayPreference<ReplaySpeed> ReplaySpeed = new( LocalNames.ReplaySpeed, _ => Config.ReplaySpeed.Normal,
        ConfigJson.Default.RememberedValueReplaySpeed, Enum.IsDefined );

    public static readonly OverlayPreference<bool> StatusInteractive = new BooleanPreference( StatusBarNames.InteractiveKey,
        config => config.Overlay.StatusBarInteractive );

    public static readonly OverlayPreference<BadgePosition> StatusPosition = new( StatusBarNames.PositionKey,
        config => config.Overlay.StatusBarPosition, ConfigJson.Default.RememberedValueBadgePosition, Enum.IsDefined );

    public static readonly OverlayPreference<BadgePosition> ZoomPosition = new( ZoomPillNames.PositionKey,
        config => config.Overlay.ZoomPillPosition, ConfigJson.Default.RememberedValueBadgePosition, Enum.IsDefined );

    private static readonly IReadOnlyDictionary<StatusBarItem, OverlayPreference<bool>> StatusItems = StatusBarNames.Items.ToDictionary(
        option => option.Item, option => ( OverlayPreference<bool> ) new BooleanPreference( StatusBarNames.ItemPrefix + option.Id,
            config => option.Read( config.Overlay ) ) );

    public static OverlayPreference<bool> StatusItem( StatusBarItem item ) => StatusItems[item];

    public static readonly OverlayPreference<bool> ClickHighlights =
        new BooleanPreference( LocalNames.ClickHighlights, config => config.ClickHighlight.Enabled );

    public static readonly OverlayPreference<bool> ToolbarPresetToasts =
        new BooleanPreference( PresetNoticeNames.Preference, config => config.Toolbar.ShowPresetToasts );

    protected OverlayPreference( ) => Entries.Add( this );

    internal abstract string Name { get; }

    internal abstract bool IsCurrent( JsonElement element, AppConfig config );

    internal static bool IsCurrent( string name, JsonElement element, AppConfig config ) =>
        Entries.Any( entry => entry.Name == name && entry.IsCurrent( element, config ) );

    private sealed class BooleanPreference( string name, Func<AppConfig, bool> authored )
        : OverlayPreference<bool>( name, authored, ConfigJson.Default.RememberedValueBoolean );
}

public class OverlayPreference<T> : OverlayPreference where T : notnull
{
    private readonly Func<AppConfig, T> _authored;

    private readonly JsonTypeInfo<RememberedValue<T>> _typeInfo;

    private readonly Func<T, bool> _isValid;

    /// <param name="isValid">Whether a stored value is one the setting can take, such as a defined corner; any value by default.</param>
    internal OverlayPreference( string name, Func<AppConfig, T> authored, JsonTypeInfo<RememberedValue<T>> typeInfo, Func<T, bool>? isValid = null )
    {
        Name = name;
        _authored = authored;
        _typeInfo = typeInfo;
        _isValid = isValid ?? (static _ => true);
    }

    internal override string Name { get; }

    internal override bool IsCurrent( JsonElement element, AppConfig config )
    {
        var remembered = Read( element );
        return remembered is not null && _isValid( remembered.Value ) && EqualityComparer<T>.Default.Equals( remembered.Seed, _authored( config ) ) &&
               !EqualityComparer<T>.Default.Equals( remembered.Seed, remembered.Value );
    }

    internal T Resolve( ImmutableDictionary<string, JsonElement> values, AppConfig config )
    {
        if ( values.TryGetValue( Name, out var element ) && IsCurrent( element, config ) )
        {
            return Read( element )!.Value;
        }

        return _authored( config );
    }

    internal ImmutableDictionary<string, JsonElement> Set( ImmutableDictionary<string, JsonElement> values, AppConfig config, T value )
    {
        var seed = _authored( config );
        if ( EqualityComparer<T>.Default.Equals( seed, value ) )
        {
            return values.Remove( Name );
        }

        return values.SetItem( Name, JsonSerializer.SerializeToElement( new( seed, value ), _typeInfo ) );
    }

    private RememberedValue<T>? Read( JsonElement element )
    {
        try
        {
            return element.Deserialize( _typeInfo );
        }
        catch ( JsonException )
        {
            return null;
        }
    }
}

file static class LocalNames
{
    internal const string StatusBar = "statusBar";

    internal const string FloatingBadge = "floatingBadge";

    internal const string ZoomPill = "zoomPill";

    internal const string InputHud = "inputHud";

    internal const string InputHudPosition = "inputHudPosition";

    internal const string ClickHighlights = "clickHighlights";

    internal const string ReplayFormat = "replayFormat";

    internal const string ReplayRange = "replayRange";

    internal const string ReplayScope = "replayScope";

    internal const string ReplaySpeed = "replaySpeed";
}
