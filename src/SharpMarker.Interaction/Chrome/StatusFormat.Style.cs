using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Interaction.Chrome;

internal static partial class StatusFormat
{
    internal static StatusVisual Styled( StatusVisual visual, PresentationConfig options )
    {
        if ( IsDefaultStyle( options ) )
        {
            return visual;
        }

        var font = StatusVisual.Font;
        if ( options.StatusBarFontSize != StatusBarNames.DefaultFontSize )
        {
            font = font with { Size = MathF.Max( 1, options.StatusBarFontSize ) };
        }

        font = font with { Family = options.StatusBarFontFamily ?? font.Family };

        return visual with
        {
            TextStyle = font,
            Padding = MathF.Max( 0, options.StatusBarPadding ),
            DotRadius = MathF.Max( 0, options.StatusBarDotRadius ),
            Background = Rgba.TryParseHex( options.StatusBarBackground, out var background ) ? background : null,
            TextColor = Rgba.TryParseHex( options.StatusBarText, out var text ) ? text : null
        };
    }

    private static bool IsDefaultStyle( PresentationConfig options ) => options.StatusBarFontSize == StatusBarNames.DefaultFontSize &&
        options.StatusBarPadding == StatusBarNames.DefaultPadding && options.StatusBarDotRadius == StatusBarNames.DefaultDotRadius &&
        options.StatusBarBackground is null && options.StatusBarText is null && options.StatusBarFontFamily is null;

    private static void AddSelection( AppState state, List<StatusSegment> parts, UiText text )
    {
        if ( state.StatusSelection.For( state, text ) is { } selection )
        {
            parts.Insert( 0, selection );
        }
    }
}
