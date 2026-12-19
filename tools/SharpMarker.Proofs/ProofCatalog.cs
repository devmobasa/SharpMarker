using System.Collections.Immutable;
using System.Text;

namespace SharpMarker.Proofs;

/// <summary>
/// Every proof smproof can run, by group and name; help and option parsing both read it. Each family of proofs lists its own in a
/// partial file of this class.
/// </summary>
internal static partial class ProofCatalog
{
    /// <summary>Options every proof accepts: where its evidence goes, the application and how to run it, and the compositor's libraries.</summary>
    internal static readonly ImmutableArray<string> Common =
    [
        ProofOptions.OutputOption, ProofOptions.AppOption, ProofOptions.DotnetOption,
        ProofOptions.AquamarineOption, ProofOptions.CompositorOption, ProofOptions.PodmanStorageOption, ProofOptions.PodmanRunrootOption
    ];

    internal static readonly ImmutableArray<Proof> All =
    [
        Compositors.CompositorProbe.Proof,
        Demos.ConfiguratorStartup.Proof,
        Spikes.KeyboardReclaimExperiment.Proof,
        Demos.MonitorRuntime.Proof,
        Demos.MarkdownExport.Proof,
        Demos.LiteralInput.Proof,
        Demos.MonitorReclaim.Proof,
        Demos.MonitorReclaim.ClientProof,
        Demos.MonitorLifecycle.Proof,
        Demos.MonitorIme.Proof,
        Spikes.InterfaceLanguages.InterfaceLanguageProof.Proof,
        Spikes.VisualAuditSheets.Proof,
        Demos.StickyNotes.Proof, Demos.StatusBar.Proof, Demos.RadialMenu.Proof, Demos.PaletteLanding.Proof,
        Demos.PresenterMode.Proof, Demos.Passthrough.Proof, Demos.InputHud.Proof, Demos.Measure.Proof, Demos.HistoryPlayback.Proof, Demos.PdfExport.Proof,
        Demos.BidiExports.Proof, Demos.ColorProfiles.Proof, Demos.Onboarding.Proof, Demos.PaletteShortcuts.Proof, Demos.DirectCapture.Proof,
        Demos.RegionReview.Proof,
        Demos.BoardPeek.Proof, Demos.StrokeHalo.Proof, Demos.ControlsDodge.Proof,
        Demos.FontPicker.Proof, Demos.QuickHelp.Proof, Demos.BoardBadge.Proof, Demos.DuplicateBoard.Proof,
        .. Phase6, .. Phase7, .. Phase9,
        .. Overlay, .. Showcases.Showcase.Proofs, Spikes.PortalHold.Proof, Spikes.PortalHoldB.Proof, Tray.TrayDemo.Proof, Demos.ServiceSetup.Proof,
        Showcases.BoardsKeyboardShowcase.Proof,
        Demos.PassthroughHold.Proof, Demos.PassthroughChips.Proof, Demos.PassthroughHoldCli.Proof, Demos.ScreenRecordingCapture.Proof,
        Ink.PressureRoundTrip.Proof, Ink.PressureFrames.Proof, Spikes.MonitorExperiment.Proof, Demos.Monitors.Proof, Demos.MonitorNewOutputs.Proof,
        Demos.MonitorLayouts.Proof, Demos.MonitorPages.Proof,
        Demos.MonitorZoom.Proof, Demos.MonitorFreeze.Proof, Demos.MonitorPresentation.Proof, Demos.MonitorPicture.Proof,
        Measurements.MonitorsFourK.Proof
    ];

    public static Proof Find( string group, string name ) => All.FirstOrDefault( proof => proof.Group == group && proof.Name == name ) ??
                                                             throw new ArgumentException( $"Unknown proof: {group} {name}\n\n" + Help );

    public static string Help
    {
        get
        {
            var text = new StringBuilder( "Usage: smproof GROUP NAME --output PATH [--app PATH] [--dotnet PATH] [--aquamarine PATH] " +
                                          "[--compositor hyprland|sway|kwin] [OPTIONS]\n\n" +
                                          "Runs a proof and writes its evidence and result.json to --output; offline spikes do not start a compositor.\n\n" );

            foreach ( var group in All.GroupBy( proof => proof.Group ) )
            {
                text
                    .Append( group.Key )
                    .Append( ":\n" );

                foreach ( var proof in group )
                {
                    text
                        .Append( "  " )
                        .Append( proof.Name.PadRight( 22 ) )
                        .Append( proof.Summary )
                        .Append( '\n' );
                }
            }

            return text
                .ToString( )
                .TrimEnd( );
        }
    }

    public static string Usage( Proof proof )
    {
        var required = proof.Required.Select( option => " " + option + " VALUE" );
        var optional = proof
            .Optional.Select( option => " [" + option + " VALUE]" )
            .Concat( proof.Flags.Select( flag => " [" + flag + "]" ) );

        return $"Usage: smproof {proof.Group} {proof.Name} --output PATH{string.Concat( required )}{string.Concat( optional )}\n\n{proof.Summary}";
    }
}
