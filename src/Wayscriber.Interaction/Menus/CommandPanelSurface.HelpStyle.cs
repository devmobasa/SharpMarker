using Wayscriber.Config;
using Wayscriber.Domain;
using Wayscriber.Interaction.Names;
using Wayscriber.Interaction.Runtime.Core;

namespace Wayscriber.Interaction.Menus;

internal sealed partial class CommandPanelSurface
{
    private (PresentationConfig Style, TouchConfig Touch, bool Relevant, bool Pan)? _lastHelpStyle;

    private (PresentationConfig, TouchConfig, bool, bool) CurrentHelpStyle => (HelpStyle, _app.TouchSettings, _app.TouchRelevant, _app.PanButtonsVisible);

    private HelpStyleVisual? _helpVisual;

    private PresentationConfig HelpStyle => _app.HelpStyle;

    private float HelpInset => Id.Value != SurfaceNames.Help ? 0 : HelpPadding( _bounds.Width, FreeArea.Height );

    private Rect2 ContentBounds => new( _bounds.Left + HelpInset, _bounds.Top + HelpInset, _bounds.Right - HelpInset, _bounds.Bottom - HelpInset );

    private float HelpRowHeight => Math.Clamp( HelpStyle.HelpLineHeight, HelpOverlayNames.MinimumLineHeight, HelpOverlayNames.MaximumLineHeight );

    private float HelpHeaderHeight
    {
        get
        {
            if ( HelpStyle.HelpLineHeight == HelpOverlayNames.DefaultLineHeight )
            {
                return HelpOverlayNames.DefaultLineHeight;
            }

            return MathF.Min( MathF.Max( HelpOverlayNames.DefaultLineHeight, HelpRowHeight ), FreeArea.Height / 4 );
        }
    }

    private WidgetVisual StyledHelp( WidgetVisual visual ) => Id.Value == SurfaceNames.Help ? visual with { HelpStyle = _helpVisual } : visual;

    private HelpStyleVisual CreateHelpVisual( )
    {
        var size = Math.Clamp( HelpStyle.HelpFontSize, HelpOverlayNames.MinimumFontSize, HelpOverlayNames.MaximumFontSize );
        var border = Math.Clamp( HelpStyle.HelpBorderWidth, 0, HelpOverlayNames.MaximumBorderWidth );

        return new( size / HelpOverlayNames.DefaultFontSize, border,
            HelpColors.Parse( HelpStyle.HelpBackground ), HelpColors.Parse( HelpStyle.HelpBorderColor ), HelpColors.Parse( HelpStyle.HelpTextColor ) );
    }

    private float HelpPadding( float width, float availableHeight )
    {
        if ( Id.Value != SurfaceNames.Help )
        {
            return 0;
        }

        var limit = MathF.Min( HelpOverlayNames.MaximumPadding, MathF.Min( width, availableHeight ) / 4 );

        return Math.Clamp( HelpStyle.HelpPadding, 0, limit );
    }

    private const float HelpSearchWidth = 250;

    private const float HelpSearchHeight = 30;

    /// <summary>How far in from the header's right end the button stands, clear of what the filter says.</summary>
    private const float HelpSearchInset = 130;

    /// <summary>The least width that fits the title, the button and the filter side by side.</summary>
    private const float HelpSearchRoom = 560;

    /// <summary>Where Help's button for the palette stands: in its header, so that it stays in view as the list scrolls.</summary>
    private Rect2? HelpSearchBounds
    {
        get
        {
            if ( Id.Value != SurfaceNames.Help || Quick || _app.PaletteKey is null || ContentBounds.Width < HelpSearchRoom )
            {
                return null;
            }

            var right = ContentBounds.Right - HelpSearchInset;
            var top = ContentBounds.Top + (Header - HelpSearchHeight) / 2;

            return new( right - HelpSearchWidth, top, right, top + HelpSearchHeight );
        }
    }

    /// <summary>Consume a repeat or search the palette if full Help, which only lists bound commands, found no match.</summary>
    private bool ShouldHandleEnterBeforeShortcuts( bool repeat ) => repeat || Id.Value == SurfaceNames.Help && !Quick && Count == 0 && Typed.Length > 0;

    /// <summary>Leaves Help for the palette, with any words it found nothing for already typed.</summary>
    private Outcome SearchThePalette( string query )
    {
        _app.KeyUsed( CommandNames.OpenCommandPalette );
        _app.Close( Id );

        return _app.OpenPaletteSearching( query );
    }
}

/// <summary>A colour Help's style names, or none when the setting holds no valid hex colour.</summary>
file static class HelpColors
{
    internal static Rgba? Parse( string? value ) => Rgba.TryParseHex( value, out var color ) ? color : null;
}
