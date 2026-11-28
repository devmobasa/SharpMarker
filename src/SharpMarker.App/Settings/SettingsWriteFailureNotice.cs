using SharpMarker.Config;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.App;

internal sealed record SettingsWriteFailureNotice( SettingsWriteKind Kind, string File, SettingsError? Error, ApplicationLanguages Languages ) : WorkerNotice
{
    protected override string FormatDiagnostic( UiText text ) => Format( text, Error?.ToString( ) ?? string.Empty );

    public override string Format( UiText text ) => Format( text, text.Configuration.Error( Error ) );

    private string Format( UiText text, string error )
    {
        var name = Languages.Resolve( text.Language ).Text.Settings.Names[Kind];
        var problem = text.AppNotices.SettingsSaveFailed( name, error );

        return text.Decisions.NamedProblem( File, problem );
    }
}
