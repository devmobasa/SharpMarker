using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

internal static class PanelScenario
{
    internal static Scenario Selected( ) => Scenario
        .Start( )
        .Command( CommandNames.EnterRectangleMode )
        .Press( 200, 200 )
        .Move( 300, 250 )
        .Release( )
        .Command( CommandNames.EnterSelectMode )
        .Command( CommandNames.SelectAllObjects );

    internal static void Open( Scenario s, string panel )
    {
        switch ( panel )
        {
            case "palette":
                s.Command( CommandNames.OpenCommandPalette );

                break;
            case "menu":
                s
                    .Press( 450, 300, button: MouseButton.Right )
                    .Release( button: MouseButton.Right );

                break;
            case "help":
                s.Command( CommandNames.ToggleHelp );

                break;
            case "boards":
                s.Command( CommandNames.ToggleSceneList );
                s.App.SettleVisualTransitions( );

                break;
            case "toolbar":
                s.Key( TestKeys.ShiftF8 );

                break;
            case "properties":
                s
                    .Command( CommandNames.OpenSelectionProperties )
                    .Key( TestKeys.Down );

                break;
            default:
                throw new ArgumentOutOfRangeException( nameof( panel ) );
        }
    }
}
