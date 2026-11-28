using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Operations;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App;

internal sealed record SessionSaveConditionNotice( string File, SessionOperationError? Operation, SaveError? Save, LoadError? Load,
    ApplicationLanguages Languages ) : WorkerNotice
{
    public override string Format( UiText text )
    {
        var failures = Languages.Resolve( text.Language ).Text.Sessions;
        var result = new SessionOperationResult( null, Operation ) { SaveError = Save, LoadError = Load };
        var problem = text.Workers.SessionSaveFailed( failures.For( result ) );

        return text.Decisions.NamedProblem( File, problem );
    }
}
