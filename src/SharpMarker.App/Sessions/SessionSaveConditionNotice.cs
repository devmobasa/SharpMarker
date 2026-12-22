using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.App;

internal sealed record SessionSaveConditionNotice( string File, SessionFailureReason Reason, ApplicationLanguages Languages ) : WorkerNotice
{
    public override string Format( UiText text )
    {
        var failures = Languages.Resolve( text.Language ).Text.Sessions;
        var problem = text.Workers.SessionSaveFailed( failures.For( Reason ) );

        return text.Decisions.NamedProblem( File, problem );
    }
}
