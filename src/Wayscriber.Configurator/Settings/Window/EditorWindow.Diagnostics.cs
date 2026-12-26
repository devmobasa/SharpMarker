using Wayscriber.Configurator.Model;
using Wayscriber.Services;
using Wayscriber.Services.Diagnostics;

namespace Wayscriber.Configurator;

public sealed partial class EditorWindow
{
    private void OpenDiagnosticFix( DoctorFix fix )
    {
        if ( fix == DoctorFix.Keybindings )
        {
            ShowSection( Wayscriber.Config.ConfiguratorSections.Keybindings );
            var state = Bindings?.CaptureViewState( );
            if ( state is not null )
            {
                Bindings?.RestoreViewState( state with { Filter = KeybindingFilter.TakenByHyprland } );
            }
        }
        else if ( fix == DoctorFix.Background )
        {
            ShowSection( Wayscriber.Config.ConfiguratorSections.Background );
        }
    }

    /// <summary>Where the Diagnostics page reads its report. Tests replace it; production asks the overlay executable beside Settings.</summary>
    internal Func<CancellationToken, Task<DoctorReport?>> DiagnosticsSource { get; set; } = ReadDiagnosticsAsync;

    internal Func<CancellationToken, Task<FramePerformance>> PerformanceSource { get; set; } = DoctorReadings.ReadPerformanceAsync;

    private static Task<DoctorReport?> ReadDiagnosticsAsync( CancellationToken stop ) => DoctorReadings.ReadAsync( AppContext.BaseDirectory, stop );
}
