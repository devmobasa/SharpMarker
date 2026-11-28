using SharpMarker.Diagnostics;

namespace SharpMarker.Tooling;

internal sealed record MacPreviewSmokeReport( bool Passed, IReadOnlyList<MacSmokeEvent> Steps )
{
    internal static MacPreviewSmokeReport Aggregate( IReadOnlyList<MacSmokeEvent> events, bool withScreen )
    {
        var ordered = events
            .Select( item => item.Step )
            .SequenceEqual( MacSmokeProtocol.Steps );
        var steps = new List<MacSmokeEvent>( );
        foreach ( var name in MacSmokeProtocol.Steps )
        {
            var matches = events
                .Where( item => item.Step == name )
                .ToArray( );
            if ( matches.Length != 1 )
            {
                steps.Add( new( name, MacSmokeProtocol.Fail, "Missing or duplicate event." ) );

                continue;
            }

            var item = matches[0];
            if ( !IsAccepted( item, withScreen ) )
            {
                item = item with { Status = MacSmokeProtocol.Fail, Reason = "Invalid or unsuccessful result: " + item.Reason };
            }

            steps.Add( item );
        }

        var passed = ordered && steps.All( step => step.Status != MacSmokeProtocol.Fail );

        return new( passed, steps );
    }

    private static bool IsAccepted( MacSmokeEvent item, bool withScreen )
    {
        if ( string.IsNullOrWhiteSpace( item.Reason ) )
        {
            return false;
        }

        var screenSteps = MacSmokeProtocol.PhaseSteps( MacSmokeProtocol.Screen );
        if ( !withScreen && screenSteps.Contains( item.Step ) )
        {
            return item.Status == MacSmokeProtocol.Skip;
        }

        return item.Status == MacSmokeProtocol.Pass || item.Step == MacSmokeProtocol.Replay && item.Status == MacSmokeProtocol.Skip;
    }
}
