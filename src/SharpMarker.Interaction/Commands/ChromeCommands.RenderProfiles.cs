using SharpMarker.Config;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Commands;

internal sealed partial class ChromeCommands
{
    /// <summary>A colour profile for this run: only how the drawing is shown and exported changes, never the session.</summary>
    internal Outcome ChooseColors( ColorProfile profile )
    {
        State.ColorProfile = profile;
        State.Notices.Tell( ColorProfileNotice( profile ) );

        return Outcome.Consumed;
    }

    private string ColorProfileNotice( ColorProfile profile )
    {
        if ( !State.Config.RenderProfiles.ApplyToCanvas )
        {
            return _owner.UiText.ChromeNotices.ColourProfileSelectedCanvasPreviewOff;
        }

        var text = _owner.UiText.ChromeNotices;
        var exported = State.Config.RenderProfiles.Export == RenderProfileExport.Active;

        return profile switch
        {
            ColorProfile.Print => text.PrintProfile( exported ),
            ColorProfile.HighContrast => text.HighContrastProfile( exported ),
            _ => text.NormalColours
        };
    }

    private Outcome CycleProfile( int direction )
    {
        var ids = new List<string> { RenderProfileNames.Normal, RenderProfileNames.Print, RenderProfileNames.HighContrast };
        ids.AddRange( State.Config.RenderProfiles.Profiles.Select( profile => profile.Id ) );
        var index = ids.IndexOf( State.RenderProfileId );
        State.RenderProfileId = ids[(Math.Max( 0, index ) + direction + ids.Count) % ids.Count];
        var text = _owner.UiText.ChromeNotices;
        State.Notices.Tell( State.RenderProfileId == RenderProfileNames.Normal ? text.NormalColours : text.RenderProfile( State.RenderProfileLabel ) );

        return Outcome.Consumed;
    }
}
