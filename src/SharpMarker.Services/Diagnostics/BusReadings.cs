using System.Collections.Frozen;
using System.Collections.Immutable;
using SharpMarker.Services.Portals;

namespace SharpMarker.Services.Diagnostics;

/// <summary>The doctor's portal and tray rows, from what <see cref="BusProbes"/> finds on the session bus.</summary>
internal static class BusReadings
{
    /// <summary>What each portal interface Wayscriber calls is used for.</summary>
    private static readonly FrozenDictionary<string, ImmutableArray<DoctorFeature>> PortalFeatures = Features( ).ToFrozenDictionary( StringComparer.Ordinal );

    internal static async Task<DoctorPortals> PortalsAsync( string? address, CancellationToken stop )
    {
        if ( string.IsNullOrWhiteSpace( address ) )
        {
            return new( DoctorReach.Unset, null, [] );
        }

        var (interfaces, failure) = await BusProbes.PortalVersionsAsync( address, stop )
            .ConfigureAwait( false );

        if ( failure is not null )
        {
            return new( DoctorReach.Failed, failure, [] );
        }

        return new( DoctorReach.Reached, null, [.. interfaces.Select( Portal )] );
    }

    internal static async Task<DoctorTray> TrayAsync( string? address, CancellationToken stop )
    {
        if ( string.IsNullOrWhiteSpace( address ) )
        {
            return new( DoctorReach.Unset, null, null );
        }

        var (present, failure) = await BusProbes.TrayHostAsync( address, stop )
            .ConfigureAwait( false );

        return failure is null ? new( DoctorReach.Reached, present, null ) : new( DoctorReach.Failed, null, failure );
    }

    private static DoctorPortal Portal( (string Interface, uint? Version) portal ) => new( portal.Interface, portal.Version, PortalFeatures[portal.Interface] );

    private static Dictionary<string, ImmutableArray<DoctorFeature>> Features( ) => new( StringComparer.Ordinal )
    {
        [ProtocolNames.OrgFreedesktopPortalScreenshot] = [DoctorFeature.PortalScreenshots, DoctorFeature.ColorPicker],
        [DoctorNames.FileChooser] = [DoctorFeature.FileDialogs],
        [DoctorNames.OpenUri] = [DoctorFeature.OpenFolders],
        [DoctorNames.GlobalShortcuts] = [DoctorFeature.GlobalShortcuts]
    };
}
