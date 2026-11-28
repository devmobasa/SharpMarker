using System.Text.Json.Serialization;

namespace SharpMarker.Config;

/// <summary>
/// The colours of the overlay's own chrome. Auto follows the desktop portal; no preference uses dark.
/// </summary>
public enum UiTheme
{
    [JsonStringEnumMemberName( "auto" )] Auto,

    [JsonStringEnumMemberName( "dark" )] Dark,

    [JsonStringEnumMemberName( "light" )] Light
}

/// <summary>
/// Whether the overlay's chrome animates. On reduces motion: fades show in full for their time and then go, slides and the palette's
/// landing jump to where they end, and the text scan band stays still. Auto follows the desktop portal's preference. Written
/// in the configuration as auto, on and off.
/// </summary>
public enum ReducedMotion
{
    [JsonStringEnumMemberName( "auto" )] Auto,

    [JsonStringEnumMemberName( "on" )] On,

    [JsonStringEnumMemberName( "off" )] Off
}

/// <summary>The interface language, independent of drawing text and stored names, and the chrome's theme and motion.</summary>
public sealed record UiConfig
{
    public string Language { get; init; } = UiLanguageNames.Automatic;

    public UiTheme Theme { get; init; } = UiTheme.Auto;

    public string Accent { get; init; } = UiAccentNames.Default;

    [JsonIgnore]
    public bool DesktopLight { get; init; }

    [JsonIgnore]
    public string? DesktopAccent { get; init; }

    [JsonIgnore]
    public bool DesktopReducedMotion { get; init; }

    public ReducedMotion ReducedMotion { get; init; } = ReducedMotion.Auto;

    /// <summary>The light theme, or Auto when the portal prefers light.</summary>
    [JsonIgnore]
    public bool LightChrome => IsLight( Theme );

    /// <summary>Whether <paramref name="theme"/>, chosen here or previewed, shows the light chrome on this desktop.</summary>
    public bool IsLight( UiTheme theme ) => theme == UiTheme.Light || theme == UiTheme.Auto && DesktopLight;

    /// <summary>Chrome animations snap when reduced motion is On, or Auto and requested by the portal.</summary>
    [JsonIgnore]
    public bool MotionReduced => ReducedMotion == ReducedMotion.On || ReducedMotion == ReducedMotion.Auto && DesktopReducedMotion;

    public UiConfig Normalize( ) => this with
    {
        Language = UiLanguages.CanonicalSetting( Language ) ?? UiLanguageNames.English,
        Theme = Enum.IsDefined( Theme ) ? Theme : UiTheme.Auto,
        Accent = UiAccentNames.IsValid( Accent ) ? Accent.Trim( ) : UiAccentNames.Default,
        ReducedMotion = Enum.IsDefined( ReducedMotion ) ? ReducedMotion : ReducedMotion.Auto
    };
}

public static class UiAccentNames
{
    public const string Key = "accent";

    public const string Path = "ui.accent";

    public const string Default = "default";

    public const string Desktop = "desktop";

    public const string DefaultColor = "#3584E4";

    public static bool IsValid( string? value ) => value is Default or Desktop || HexColors.IsOpaque( value?.Trim( ) );
}

/// <summary>Stable configuration and companion protocol names.</summary>
public static class UiLanguageNames
{
    public const string Section = "ui";

    public const string Language = "language";

    public const string Path = "ui.language";

    public const string Automatic = "auto";

    public const string English = "en";

    public const string SimplifiedChinese = "zh-CN";

    /// <summary>English's name in every catalogue, so a reader of any language can find the way back.</summary>
    public const string EnglishEndonym = "English";

    /// <summary>Simplified Chinese's name in every catalogue.</summary>
    public const string SimplifiedChineseEndonym = "简体中文";

    public const string Override = "WAYSCRIBER_LANGUAGE";

    public const string Argument = "--ui-language";

    public const string RecoveryAliases = "language locale chinese 中文 语言 简体中文";
}
