using SharpMarker.Domain;

namespace SharpMarker.Interaction.Runtime.Host;

public sealed partial class AppState
{
    /// <summary>Only pages receiving new content must fit; an unrelated page above a lowered limit stays untouched.</summary>
    internal bool ExceedsShapeLimit( Session candidate, Session? before = null )
    {
        before ??= Session;
        if ( ReferenceEquals( candidate.Document, before.Document ) )
        {
            return false;
        }

        foreach ( var page in candidate.Document.AllScenes( ) )
        {
            if ( page.Shapes.Length <= Config.Session.MaxShapesPerPage )
            {
                continue;
            }

            var previous = before
                .Document.AllScenes( )
                .FirstOrDefault( scene => scene.Id == page.Id );
            if ( previous is not null && page.Shapes == previous.Shapes )
            {
                continue;
            }

            return true;
        }

        return false;
    }
}
