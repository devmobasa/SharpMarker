using Avalonia.Controls;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>Discovery survives page and language rebuilds. Draft requests go to App, which alone matches roles.</summary>
internal sealed class MonitorSettingsState
{
    internal MonitorsCard? Card { get; set; }

    internal MonitorDiscovery? Discovery { get; private set; }

    internal Action<MonitorDiscoveryRequest>? Request { get; set; }

    internal Action<MonitorDiscovery?>? ShowPreferredOutput { get; set; }

    internal event Action<string?>? WindowsPreviewReportChanged;

    private MonitorsConfig? _requested;

    internal void Update( MonitorDiscovery? discovery )
    {
        Discovery = discovery;
        Card?.ShowDiscovery( discovery );
        ShowPreferredOutput?.Invoke( discovery );
        WindowsPreviewReportChanged?.Invoke( discovery?.WindowsPreviewReport );
    }

    internal void Show( PresentationConfig overlay )
    {
        Card?.Show( overlay.Monitors );
        Card?.ShowParticipation( overlay.UseSeveralMonitors );
        if ( _requested != overlay.Monitors )
        {
            _requested = overlay.Monitors;
            Request?.Invoke( new( MonitorDiscoveryProtocol.Version, overlay.Monitors ) );
        }
    }

    internal void AddTo( StackPanel page, ConfigurationDocument document, Action refresh, ConfiguratorText text )
    {
        void Change( Func<MonitorsConfig, MonitorsConfig> change )
        {
            document.Update( config => config with { Overlay = config.Overlay with { Monitors = change( config.Overlay.Monitors ) } } );
            refresh( );
        }

        Card = new( ( ) => document.Config.Overlay.Monitors, Change, text.Editor, text.Controls );
        Card.AddTo( page );
        Card.ShowParticipation( document.Config.Overlay.UseSeveralMonitors );
        if ( Discovery is { } discovery )
        {
            Card.ShowDiscovery( discovery );
        }

        // A lazy page can be built after the document's most recent refresh.
        Show( document.Config.Overlay );
    }
}
