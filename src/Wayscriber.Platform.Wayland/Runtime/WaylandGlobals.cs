using System.Collections.Immutable;
using global::Wayland;
using Microsoft.Extensions.Logging.Abstractions;
using Wayscriber.Interaction.Names;

namespace Wayscriber.Platform.Wayland;

/// <summary>One global the compositor advertises, at the highest version it offers.</summary>
public sealed record WaylandGlobal( string Interface, uint Version );

/// <summary>What one registry read found: the advertised globals, or why the display could not be reached.</summary>
public sealed record WaylandRegistrySnapshot( string? Error, ImmutableArray<WaylandGlobal> Globals )
{
    public bool Connected => Error is null;
}

/// <summary>
/// The globals <see cref="WaylandConnection"/> binds, and a read of what a compositor advertises. The read connects, lists the registry
/// once and disconnects; it binds nothing and creates no surface.
/// </summary>
public static class WaylandGlobals
{
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds( 5 );

    /// <summary>Every interface the connection's registry listener binds, in the order the diagnostics report lists them.</summary>
    public static ImmutableArray<string> Bound { get; } =
    [
        WaylandInterfaceNames.WlCompositor, WaylandInterfaceNames.WlShm, WaylandInterfaceNames.ZwlrLayerShellV1, WaylandInterfaceNames.XdgWmBase,
        WaylandInterfaceNames.WlOutput, WaylandInterfaceNames.ZxdgOutputManagerV1, WaylandInterfaceNames.WlSeat, WaylandInterfaceNames.XdgActivationV1,
        WaylandInterfaceNames.WpCursorShapeManagerV1, WaylandInterfaceNames.ZwpTextInputManagerV3, WaylandInterfaceNames.WpFractionalScaleManagerV1,
        WaylandInterfaceNames.WpViewporter, WaylandInterfaceNames.WpPresentation, WaylandInterfaceNames.ExtImageCopyCaptureManagerV1,
        WaylandInterfaceNames.ExtOutputImageCaptureSourceManagerV1, WaylandInterfaceNames.ZwlrScreencopyManagerV1, WaylandInterfaceNames.ZwpTabletManagerV2,
        WaylandInterfaceNames.ZwpPointerGesturesV1, WaylandInterfaceNames.ZwlrVirtualPointerManagerV1, WaylandInterfaceNames.OrgKdeKwinFakeInput
    ];

    /// <param name="displayName">A display socket name or absolute socket path; null uses <c>WAYLAND_DISPLAY</c>.</param>
    public static WaylandRegistrySnapshot Read( string? displayName, TimeSpan? timeout = null, CancellationToken cancellationToken = default )
    {
        var budget = timeout ?? DefaultTimeout;
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual( budget, TimeSpan.Zero );
        cancellationToken.ThrowIfCancellationRequested( );

        WaylandDisplay display;
        try
        {
            display = WaylandDisplay.Connect( displayName, NullLogger.Instance );
        }
        catch ( WaylandException error )
        {
            return new( error.Message, [] );
        }

        using ( display )
        {
            return List( display, budget, cancellationToken );
        }
    }

    private static WaylandRegistrySnapshot List( WaylandDisplay display, TimeSpan timeout, CancellationToken stop )
    {
        var listener = new Listener( );
        WlRegistry? registry = null;
        try
        {
            registry = display.CreateRegistry( );
            registry.Events = listener;
            WaylandProbe.Wait( display, timeout, stop );

            return new( null, listener.Globals( ) );
        }
        catch ( Exception error ) when ( error is WaylandException or IOException or TimeoutException )
        {
            return new( error.Message, [] );
        }
        finally
        {
            registry?.DestroyProxy( );
        }
    }

    /// <summary>Records each advertisement; an interface advertised more than once keeps its highest version.</summary>
    private sealed class Listener : WlRegistry.IEvents
    {
        private readonly Dictionary<string, uint> _versions = new( StringComparer.Ordinal );

        public void OnGlobal( uint name, string @interface, uint version ) =>
            _versions[@interface] = Math.Max( version, _versions.GetValueOrDefault( @interface ) );

        public void OnGlobalRemove( uint name )
        {
        }

        internal ImmutableArray<WaylandGlobal> Globals( ) =>
        [
            .. _versions
                .OrderBy( pair => pair.Key, StringComparer.Ordinal )
                .Select( pair => new WaylandGlobal( pair.Key, pair.Value ) )
        ];
    }
}
