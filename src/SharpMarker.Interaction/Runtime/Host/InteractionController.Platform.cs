using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
namespace SharpMarker.Interaction.Runtime.Host;

public sealed partial class InteractionController
{
    /// <summary>Platform reports retain their identity until the owner resolves the current interface text.</summary>
    public void ReportPlatformNotice( PlatformNoticeId kind ) => Tell( UiText.Platform.Messages[kind] );

    public void ReportOutputMoved( string? name ) => Tell( UiText.Platform.MovedToOutput( name ) );

    public string OutputDisplayName( uint id ) => UiText.Platform.OutputName( id );
}
