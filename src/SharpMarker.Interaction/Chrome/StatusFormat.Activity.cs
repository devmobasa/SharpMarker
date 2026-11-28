using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Runtime.Host;
namespace SharpMarker.Interaction.Chrome;

internal static partial class StatusFormat
{
    private static void AddActivity( AppState state, List<StatusSegment> parts, UiText text )
    {
        var activity = state.Operations.History;
        if ( !state.StatusBarOptions.ShowStatusContextIndicators || activity.RunningCount == 0 && activity.UnreadCount == 0 )
        {
            return;
        }

        parts.Add( new( text.Activity.Segment( activity.RunningCount, activity.UnreadCount ), StatusAction.Activity, text.Activity.Title ) );
    }
}
