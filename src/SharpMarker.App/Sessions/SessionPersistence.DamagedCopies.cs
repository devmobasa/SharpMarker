using SharpMarker.Interaction.Sessions;

namespace SharpMarker.App;

internal sealed partial class SessionPersistence
{
    /// <summary>Facts read by the session worker; adoption and save delivery publish them only on the owner thread.</summary>
    internal DamagedSessionCopies DamagedCopies { get; private set; } = DamagedSessionCopies.None;

    internal void UpdateDamagedCopies( DamagedSessionCopies copies )
    {
        if ( copies.SessionPath == ActivePath )
        {
            DamagedCopies = copies;
        }
    }
}
