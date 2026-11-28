using System.Collections.Immutable;

namespace SharpMarker.Services.Diagnostics;

public static partial class DoctorRows
{
    /// <summary>
    /// One row for each overlay shortcut Hyprland takes first: the command, then its chord and the bind that takes it. A bind that runs
    /// Wayscriber is information; any other is worth a look. Outside Hyprland, or when its binds cannot be read, one row says so.
    /// </summary>
    private static ImmutableArray<DoctorRow> HyprlandRows( DoctorHyprlandKeys keys, DoctorText text )
    {
        var labels = text.Labels;
        if ( keys.State == DoctorHyprlandState.NotHyprland )
        {
            return [new( labels[DoctorLabel.Hyprland], text.NotHyprland, DoctorStatus.Info )];
        }

        if ( keys.State == DoctorHyprlandState.Unavailable )
        {
            return [new( labels[DoctorLabel.Hyprland], text.Failed( keys.Detail ?? text.Unknown ), DoctorStatus.Warning )];
        }

        if ( keys.Keys.IsEmpty )
        {
            return [new( labels[DoctorLabel.TakenKeys], text.NoTakenKeys, DoctorStatus.Ok )];
        }

        return [.. keys.Keys.Select( key => TakenKeyRow( key, text ) )];
    }

    private static DoctorRow TakenKeyRow( DoctorTakenKey key, DoctorText text )
    {
        var status = key.Yours ? DoctorStatus.Info : DoctorStatus.Warning;
        var detail = key.Yours ? Join( text.PartSeparator, key.Bind, text.RunsSharpMarker ) : key.Bind;

        return new( text.CommandLabel( key.Command ), key.Chord, status, detail ) { Fix = key.Yours ? DoctorFix.None : DoctorFix.Keybindings };
    }
}
