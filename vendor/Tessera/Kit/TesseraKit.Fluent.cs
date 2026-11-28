using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace Tessera;

/// <summary>
/// Fluent still draws the controls Tessera does not template: text fields, choices, numeric spinners, sliders, check boxes, menus
/// and tooltips. Their resources are replaced with the kit's colours and radii, so they keep Fluent's structure and behaviour in
/// the kit's look.
/// </summary>
public sealed partial class TesseraKit
{
    /// <summary>Writes the kit's colours, radii and heights into the Fluent resources of <paramref name="resources"/>.</summary>
    public void ApplyFluentResources( IResourceDictionary resources )
    {
        ArgumentNullException.ThrowIfNull( resources );

        foreach ( var (brush, keys) in FluentBrushes( ) )
        {
            foreach ( var key in keys )
            {
                resources[key] = brush;
            }
        }

        foreach ( var (color, key) in AccentSteps( ) )
        {
            resources[key] = color;
        }

        resources[FluentKeys.ControlCornerRadius] = new CornerRadius( Metrics.ControlRadius );
        resources[FluentKeys.OverlayCornerRadius] = new CornerRadius( Metrics.CardRadius );
        resources[FluentKeys.TextControlBorderThemeThicknessFocused] = new Thickness( Metrics.BorderWidth );
        resources[FluentKeys.TextControlThemeMinHeight] = Metrics.ControlHeight;
        resources[FluentKeys.ComboBoxMinHeight] = Metrics.ControlHeight;
        resources[FluentKeys.TextControlSelectionHighlightColor] = Brushes.TextSelection;
        resources[FluentKeys.SystemErrorTextColor] = Palette.Danger.Foreground;
    }

    /// <summary>Fluent derives its accented states from the system accent and six steps around it.</summary>
    private IEnumerable<(Color Color, string Key)> AccentSteps( )
    {
        yield return (Palette.Accent, FluentKeys.SystemAccentColor);
        yield return (Palette.AccentHover, FluentKeys.SystemAccentColorLight1);
        yield return (Palette.AccentHover, FluentKeys.SystemAccentColorLight2);
        yield return (Palette.Focus, FluentKeys.SystemAccentColorLight3);
        yield return (Palette.AccentPressed, FluentKeys.SystemAccentColorDark1);
        yield return (Palette.AccentPressed, FluentKeys.SystemAccentColorDark2);
        yield return (Palette.AccentPressed, FluentKeys.SystemAccentColorDark3);
    }

    private IEnumerable<(IBrush Brush, string[] Keys)> FluentBrushes( )
    {
        yield return (Brushes.Input, [
            "TextControlBackground", "TextControlBackgroundFocused", "TextControlBackgroundDisabled",
            "ComboBoxBackground", "ComboBoxBackgroundPressed", "ComboBoxBackgroundUnfocused", "ComboBoxBackgroundDisabled"
        ]);

        yield return (Brushes.InputHover, ["TextControlBackgroundPointerOver", "ComboBoxBackgroundPointerOver"]);
        yield return (Brushes.Border, [
            "TextControlBorderBrush", "TextControlBorderBrushDisabled", "ComboBoxBorderBrush",
            "ComboBoxBorderBrushDisabled", "ComboBoxDropDownBorderBrush", "ToolTipBorderBrush", "MenuFlyoutPresenterBorderBrush",
            "FlyoutBorderThemeBrush"
        ]);

        yield return (Brushes.BorderStrong, ["TextControlBorderBrushPointerOver", "ComboBoxBorderBrushPointerOver"]);
        yield return (Brushes.Accent, ["TextControlBorderBrushFocused", "ComboBoxBorderBrushPressed", "ComboBoxBackgroundBorderBrushFocused"]);
        yield return (Brushes.Text, [
            "TextControlForeground", "TextControlForegroundPointerOver", "TextControlForegroundFocused",
            "ComboBoxForeground", "ComboBoxForegroundFocused", "ComboBoxForegroundFocusedPressed", "ComboBoxItemForeground",
            "ComboBoxItemForegroundPointerOver", "ComboBoxItemForegroundPressed", "ComboBoxItemForegroundSelected",
            "ComboBoxItemForegroundSelectedPointerOver", "ComboBoxItemForegroundSelectedPressed", "ToolTipForeground",
            "MenuFlyoutItemForeground", "MenuFlyoutItemForegroundPointerOver"
        ]);

        yield return (Brushes.TextMuted, [
            "ComboBoxDropDownGlyphForeground", "ComboBoxDropDownGlyphForegroundFocused",
            "ComboBoxDropDownGlyphForegroundFocusedPressed", "TextControlButtonForeground"
        ]);

        yield return (Brushes.TextFaint, [
            "TextControlPlaceholderForeground", "TextControlPlaceholderForegroundPointerOver",
            "TextControlPlaceholderForegroundFocused", "ComboBoxPlaceHolderForeground", "TextControlForegroundDisabled", "ComboBoxForegroundDisabled",
            "MenuFlyoutItemForegroundDisabled"
        ]);

        yield return (Brushes.Raised, ["ComboBoxDropDownBackground", "ToolTipBackground", "MenuFlyoutPresenterBackground", "FlyoutPresenterBackground"]);
        yield return (Brushes.Hover, [
            "ComboBoxItemBackgroundPointerOver", "ComboBoxItemBackgroundPressed", "MenuFlyoutItemBackgroundPointerOver",
            "MenuFlyoutItemBackgroundPressed"
        ]);

        yield return (Brushes.Selected, [
            "ComboBoxItemBackgroundSelected", "ComboBoxItemBackgroundSelectedPointerOver", "ComboBoxItemBackgroundSelectedPressed"
        ]);

        yield return (Avalonia.Media.Brushes.Transparent, [
            "ComboBoxItemBackground", "ComboBoxItemBorderBrushSelected", "ComboBoxItemBorderBrushSelectedPointerOver",
            "ComboBoxItemBorderBrushSelectedPressed", "ComboBoxItemBorderBrushPointerOver", "ComboBoxItemBorderBrushPressed",
            "MenuFlyoutItemBackground", "MenuFlyoutItemBackgroundDisabled"
        ]);

        // Fluent draws a numeric field's spinner with repeat buttons.
        yield return (Avalonia.Media.Brushes.Transparent, ["RepeatButtonBackground", "RepeatButtonBackgroundDisabled"]);
        yield return (Brushes.Hover, ["RepeatButtonBackgroundPointerOver"]);
        yield return (Brushes.Pressed, ["RepeatButtonBackgroundPressed"]);
        yield return (Brushes.Border, [
            "RepeatButtonBorderBrush", "RepeatButtonBorderBrushPointerOver", "RepeatButtonBorderBrushPressed", "RepeatButtonBorderBrushDisabled"
        ]);

        yield return (Brushes.TextMuted, ["RepeatButtonForeground"]);
        yield return (Brushes.Text, ["RepeatButtonForegroundPointerOver", "RepeatButtonForegroundPressed"]);
        yield return (Brushes.TextFaint, ["RepeatButtonForegroundDisabled"]);

        // Sliders: the track in the switch's off colour, the filled part and thumb in the accent.
        yield return (Brushes.Track, ["SliderTrackFill", "SliderTrackFillPointerOver", "SliderTrackFillPressed", "SliderTrackFillDisabled"]);
        yield return (Brushes.Accent, ["SliderTrackValueFill", "SliderThumbBackground"]);
        yield return (Brushes.AccentHover, ["SliderTrackValueFillPointerOver", "SliderThumbBackgroundPointerOver"]);
        yield return (Brushes.AccentPressed, ["SliderTrackValueFillPressed", "SliderThumbBackgroundPressed"]);
        yield return (Brushes.TextFaint, ["SliderTrackValueFillDisabled", "SliderThumbBackgroundDisabled"]);

        yield return (new ImmutableSolidColorBrush( Palette.Danger.Foreground ), ["SystemControlErrorTextForegroundBrush"]);
    }
}

/// <summary>Fluent resource keys the kit sets besides the brushes it lists by name.</summary>
file static class FluentKeys
{
    internal const string ComboBoxMinHeight = "ComboBoxMinHeight";

    internal const string ControlCornerRadius = "ControlCornerRadius";

    internal const string OverlayCornerRadius = "OverlayCornerRadius";

    internal const string SystemAccentColor = "SystemAccentColor";

    internal const string SystemAccentColorDark1 = "SystemAccentColorDark1";

    internal const string SystemAccentColorDark2 = "SystemAccentColorDark2";

    internal const string SystemAccentColorDark3 = "SystemAccentColorDark3";

    internal const string SystemAccentColorLight1 = "SystemAccentColorLight1";

    internal const string SystemAccentColorLight2 = "SystemAccentColorLight2";

    internal const string SystemAccentColorLight3 = "SystemAccentColorLight3";

    internal const string SystemErrorTextColor = "SystemErrorTextColor";

    internal const string TextControlBorderThemeThicknessFocused = "TextControlBorderThemeThicknessFocused";

    internal const string TextControlSelectionHighlightColor = "TextControlSelectionHighlightColor";

    internal const string TextControlThemeMinHeight = "TextControlThemeMinHeight";
}
