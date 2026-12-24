using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Menus;

internal sealed partial class PaletteSource
{
    /// <summary>The ways the palette can land, and not landing at all, whose row carries false in place of a style.</summary>
    private void AddLandingRows( ImmutableArray<PaletteResult>.Builder rows )
    {
        var overlay = state.Config.Overlay;
        var off = UiText.CommandPanel.LandingName( null );
        rows.Add( new( PaletteKind.Landings, off, PaletteCommandNames.LandingStyle, false ) { Current = !overlay.AnimatePalette } );
        foreach ( var style in Enum.GetValues<PaletteLandingStyle>( ) )
        {
            rows.Add( new( PaletteKind.Landings, UiText.CommandPanel.LandingName( style ), PaletteCommandNames.LandingStyle, style )
            {
                Current = overlay.AnimatePalette && style == overlay.PaletteLanding,
                Aliases = style.ToString( )
            } );
        }
    }

    private void AddChromeResults( ImmutableArray<PaletteResult>.Builder rows )
    {
        AddDrawingAreaRows( rows );

        foreach ( var profile in Enum.GetValues<ColorProfile>( ) )
        {
            var id = RenderProfileNames.Id( profile );
            rows.Add( new( PaletteKind.Profiles, UiText.CommandPanel.ProfileCaption( profile ), PaletteCommandNames.Profile, id )
            {
                Current = id == state.RenderProfileId,
                Aliases = profile.ToString( )
            } );
        }

        foreach ( var profile in state.Config.RenderProfiles.Profiles )
        {
            rows.Add( new( PaletteKind.Profiles, profile.Name, PaletteCommandNames.Profile, profile.Id )
            {
                Current = profile.Id == state.RenderProfileId
            } );
        }

        foreach ( var theme in Enum.GetValues<UiTheme>( ) )
        {
            rows.Add( new( PaletteKind.Themes, UiText.CommandPanel.ThemeName( theme ), PaletteCommandNames.Theme, theme )
            {
                Current = theme == state.Config.Ui.Theme,
                Aliases = theme.ToString( )
            } );
        }

        AddLanguageRows( rows );

        foreach ( var layout in Enum.GetValues<ToolbarLayout>( ) )
        {
            rows.Add( new( PaletteKind.Layouts, UiText.Popup.Layouts[layout], PaletteCommandNames.Layout, layout )
            {
                Current = layout == state.Toolbar.Layout,
                Aliases = layout.ToString( )
            } );
        }

        foreach ( var position in Enum.GetValues<BadgePosition>( ) )
        {
            rows.Add( new( PaletteKind.StatusPositions, PositionLabel( position ), PaletteCommandNames.StatusPosition, position )
            {
                Current = position == state.StatusBarOptions.StatusBarPosition,
                Aliases = position.ToString( )
            } );
        }

        foreach ( var position in Enum.GetValues<BadgePosition>( ) )
        {
            rows.Add( new( PaletteKind.ZoomPositions, PositionLabel( position ), PaletteCommandNames.ZoomPosition, position )
            {
                Current = position == state.StatusBarOptions.ZoomPillPosition,
                Aliases = position.ToString( )
            } );
        }

        AddLandingRows( rows );

        foreach ( var position in Enum.GetValues<InputHudPosition>( ) )
        {
            rows.Add( new( PaletteKind.HudPositions, UiText.Popup.HudPlace( position ), PaletteCommandNames.HudPosition, position )
            {
                Current = position == state.InputHudOptions.Position,
                Aliases = position.ToString( )
            } );
        }
    }

    private string PositionLabel( BadgePosition position ) => position switch
    {
        BadgePosition.TopLeft => UiText.Popup.TopLeft,
        BadgePosition.TopRight => UiText.Popup.TopRight,
        BadgePosition.BottomLeft => UiText.Popup.BottomLeft,
        _ => UiText.Popup.BottomRight
    };

    private void AddDrawingAreaRows( ImmutableArray<PaletteResult>.Builder rows )
    {
        var text = UiText.CommandPanel.MonitorSwitches;
        foreach ( var across in new[] { false, true } )
        {
            var key = across ? MonitorSwitchTextKey.AcrossSelectedMonitors : MonitorSwitchTextKey.OneMonitorAtATime;
            rows.Add( new( PaletteKind.DrawingAreas, text[key], PaletteCommandNames.UseSeveralMonitors, across )
            {
                Current = across == state.Config.Overlay.UseSeveralMonitors,
                Detail = text[MonitorSwitchTextKey.AppliesNextTime]
            } );
        }
    }
}
