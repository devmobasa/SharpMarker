using SharpMarker.Services.Persistence;

namespace SharpMarker.App;

internal static partial class SessionFileWork
{
    private static SessionOperationResult RemoveDamagedCopies( SessionFileInput input, SessionOperations operations, Func<string, bool> reserve )
    {
        var quiet = new SessionOperations( input.Files, reserveDestination: reserve, policy: input.Policy );
        var active = ActiveOperations( input, operations, quiet );
        using var source = new SessionStore( input.ActivePath, input.Files, policy: input.Policy );

        return active.RemoveDamagedCopies( source, input.Snapshot, input.Request.DamagedCopies, input.Assets );
    }
}
