using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace SharpMarker.Configurator;

/// <summary>What a sidebar count counts, which sets its colour.</summary>
internal enum CountKind
{
    /// <summary>Settings that differ from their defaults: amber, like the modified dot on a changed row.</summary>
    Changed,

    /// <summary>Search results in a section: a quiet grey.</summary>
    Results
}

/// <summary>
/// A count in the Settings sidebar as a small rounded badge, set apart from the section's title. Changed-settings counts are tinted
/// "modified" amber, the colour of the dot on a changed row, and search result counts are grey, so the two read differently at a
/// glance. A count of nothing is hidden, so a section with no changes stays plain.
/// </summary>
internal sealed class CountBadge : Border
{
    private static double BadgeFontSize => CompanionTheme.Type.Caption.Size;

    private const double MinimumWidth = 22;

    private const double HorizontalPadding = 7;

    private const double VerticalPadding = 1;

    /// <summary>Space between the badge and the end of its row, so it does not touch the sidebar's edge.</summary>
    private const double BadgeInset = 6;

    /// <summary>Round ends at any width.</summary>
    private const double PillRadius = 999;

    private static readonly IBrush ChangedFill = CompanionTheme.Brushes.Warning.Fill;

    private static readonly IBrush ChangedEdge = CompanionTheme.Brushes.Warning.Border;

    private static readonly IBrush ChangedText = CompanionTheme.Brushes.Warning.Foreground;

    private readonly TextBlock _number;

    internal CountBadge( CountKind kind )
    {
        var changed = kind == CountKind.Changed;
        _number = new TextBlock
        {
            FontSize = BadgeFontSize,
            FontWeight = CompanionTheme.Type.BodyStrong.Weight,
            Foreground = changed ? ChangedText : CompanionTheme.Brushes.TextMuted,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };

        Child = _number;
        Kind = kind;
        MinWidth = MinimumWidth;
        Padding = new Thickness( HorizontalPadding, VerticalPadding );
        CornerRadius = new CornerRadius( PillRadius );
        Background = changed ? ChangedFill : CompanionTheme.Brushes.Border;
        BorderBrush = changed ? ChangedEdge : null;
        BorderThickness = new Thickness( changed ? 1 : 0 );
        VerticalAlignment = VerticalAlignment.Center;
        Margin = new Thickness( CompanionTheme.Unit, 0, BadgeInset, 0 );
        IsVisible = false;
    }

    internal CountKind Kind { get; }

    /// <summary>The number shown, or none when the badge is hidden.</summary>
    internal string? Text => IsVisible ? _number.Text : null;

    internal void Show( int count )
    {
        _number.Text = count.ToString( CultureInfo.CurrentCulture );
        IsVisible = count > 0;
    }
}
