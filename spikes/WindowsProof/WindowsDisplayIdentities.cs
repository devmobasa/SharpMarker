using System.Security.Cryptography;
using System.Text;
using Avalonia;
using SharpMarker.Config;
using SharpMarker.DesktopPreview;

namespace SharpMarker.WindowsProof;

internal sealed record WindowsDisplayPath( string? Alias, PixelRect? Bounds, string? DevicePath, string? Name, ushort? CloneGroup = null );

/// <summary>Joins current desktop placement to independently identifiable targets from the active CCD paths.</summary>
internal static class WindowsDisplayIdentities
{
    internal static IReadOnlyList<PreviewDisplay> Attach( IReadOnlyList<PreviewDisplay> displays, IReadOnlyList<WindowsDisplayPath> paths )
    {
        var placementAliases = displays.ToLookup( display => display.OutputName, StringComparer.OrdinalIgnoreCase );
        var routes = paths.ToLookup( path => path.Alias, StringComparer.OrdinalIgnoreCase );
        var devicePaths = paths.ToLookup( path => path.DevicePath, StringComparer.OrdinalIgnoreCase );
        var desktopSources = paths.ToLookup( path => path.Bounds );
        var cloneGroups = paths.ToLookup( path => path.CloneGroup );
        var result = new List<PreviewDisplay>( displays.Count );
        foreach ( var display in displays )
        {
            var source = routes[display.OutputName].ToArray( );
            var (status, match) = Match( display, source, placementAliases[display.OutputName].Count( ), devicePaths, desktopSources, cloneGroups );
            var bounds = display.Bounds;
            result.Add( display with
            {
                Name = match?.Name ?? display.Name,
                WindowsIdentity = new( status, match?.DevicePath is { } path ? TargetId( path ) : null,
                    new( bounds.X, bounds.Y, bounds.Width, bounds.Height ), display.IsPrimary )
            } );
        }

        return result;
    }

    private static (WindowsDisplayIdentityStatus Status, WindowsDisplayPath? Match) Match( PreviewDisplay display, WindowsDisplayPath[] source,
        int placementCount, ILookup<string?, WindowsDisplayPath> devices, ILookup<PixelRect?, WindowsDisplayPath> bounds,
        ILookup<ushort?, WindowsDisplayPath> clones )
    {
        if ( display.OutputName is null || source.Length == 0 )
        {
            return (WindowsDisplayIdentityStatus.Unavailable, null);
        }

        if ( placementCount > 1 )
        {
            return (WindowsDisplayIdentityStatus.Ambiguous, null);
        }

        var path = source[0];
        if ( source.Length > 1 || path.Bounds is { } geometry && bounds[geometry].Count( ) > 1 ||
             path.CloneGroup is { } group && clones[group].Count( ) > 1 )
        {
            return (WindowsDisplayIdentityStatus.Mirrored, null);
        }

        if ( path.Bounds != display.Bounds || string.IsNullOrWhiteSpace( path.DevicePath ) )
        {
            return (WindowsDisplayIdentityStatus.Unavailable, null);
        }

        return devices[path.DevicePath].Count( ) == 1
            ? (WindowsDisplayIdentityStatus.Identified, path)
            : (WindowsDisplayIdentityStatus.Ambiguous, null);
    }

    private static string TargetId( string path ) => Convert.ToHexString( SHA256.HashData( Encoding.Unicode.GetBytes( path.ToUpperInvariant( ) ) ) );
}
