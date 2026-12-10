using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;

namespace SharpMarker.Interaction.Runtime.Host;

public sealed partial class InteractionController
{
    /// <summary>Checks the question restriction for a daemon control that acts outside the usual command dispatch.</summary>
    public string? ScreenQuestionCommandRefusal( string name, UiText replyText ) =>
        ScreenQuestion.CommandRestriction( _runtime, Commands.Get( name ), replyText )?.Text;

    public string? ExternalCommandRefusal( string name ) => ExternalCommandRefusal( name, UiText );

    public string? ExternalCommandRefusal( string name, UiText replyText ) => new ExternalCommands( _runtime, replyText ).Refusal( name );

    public ExternalCommandResult ExecuteExternalCommand( CommandDef command, string? argument, ExternalCommandOrigin origin ) =>
        ExecuteExternalCommand( command, argument, origin, UiText );

    public ExternalCommandResult ExecuteExternalCommand( CommandDef command, string? argument, ExternalCommandOrigin origin, UiText replyText ) =>
        new ExternalCommands( _runtime, replyText ).Execute( command, argument, origin );

    public bool TryTrackRegionScreenshot( string command, Action<OperationId?, Func<UiText, string>?> finished ) =>
        _runtime.RegionPicking.TryTrackScreenshot( command, finished );
}
