using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.App;

/// <summary>The session file a launch could not open, and why; the overlay began with a new session in its place.</summary>
internal sealed record UnopenedSessionNotice( string File, SessionFailureReason Reason, ApplicationLanguages Languages ) : WorkerNotice
{
    public override string Format( UiText text )
    {
        var failures = Languages.Resolve( text.Language ).Text.Sessions;

        return text.Decisions.NamedProblem( File, text.Decisions.SessionUnopened( failures.For( Reason ) ) );
    }
}
