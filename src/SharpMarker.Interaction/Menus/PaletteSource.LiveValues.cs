using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Interaction.Menus;

internal sealed partial class PaletteSource
{
    /// <summary>The last update answer the app supplied, which the Check for updates row shows; none until the first arrives.</summary>
    internal PaletteUpdateInfo? Update { get; set; }

    private DateTimeOffset? SavedAt => sessions.Info.SavedAtUtc;

    internal string? LiveValue( string command, ImmutableArray<PaletteResult> results ) => command switch
    {
        CommandNames.CheckUpdates => UpdateValue( ),
        CommandNames.SaveSession when SavedAt is { } saved => UiText.CommandPanel.SavedTime( saved ),
        PaletteCommandNames.UseSeveralMonitors => DrawingAreaValue( ),
        CommandNames.ColorProfileNormal or CommandNames.ColorProfilePrint or CommandNames.ColorProfileHighContrast =>
            ProfileValue( ),
        CommandNames.ToolbarLayoutSimple or CommandNames.ToolbarLayoutRegular or CommandNames.ToolbarLayoutAdvanced =>
            UiText.Popup.Layouts[state.Toolbar.Layout],
        CommandNames.RenameBoard => Session.Document.ActiveBoard.Name,
        CommandNames.RenameScene => Scene.Name,
        PaletteCommandNames.Font => CurrentFontFamily,
        PaletteCommandNames.Session => sessions.Info.Name,
        _ when PaletteCommands.StepKind( command ) is { } kind => CurrentChoice( command, kind, results ),
        _ => null
    };

    private string CurrentChoice( string command, PaletteKind kind, ImmutableArray<PaletteResult> results )
    {
        foreach ( var row in results )
        {
            if ( row.Kind == kind && row.Command == command && row.Current )
            {
                return row.Label;
            }
        }

        return UiText.CommandPanel.NoCurrentValue;
    }

    private string DrawingAreaValue( )
    {
        var key = state.Config.Overlay.UseSeveralMonitors ? MonitorSwitchTextKey.AcrossSelectedMonitors : MonitorSwitchTextKey.OneMonitorAtATime;

        return UiText.CommandPanel.MonitorSwitches[key];
    }

    private string ProfileValue( )
    {
        if ( RenderProfileNames.IsBuiltIn( state.RenderProfileId ) )
        {
            return UiText.CommandPanel.ProfileCaption( state.ColorProfile );
        }

        return state.RenderProfileLabel;
    }

    private string? UpdateValue( )
    {
        if ( Update is not { } update )
        {
            return null;
        }

        if ( update.Available is { } version )
        {
            return UiText.CommandPanel.VersionAvailable( version );
        }

        var hours = Math.Max( 0, ( int ) (state.Clock.UtcNow - update.Checked).TotalHours );

        return UiText.CommandPanel.UpToDate( hours );
    }
}
