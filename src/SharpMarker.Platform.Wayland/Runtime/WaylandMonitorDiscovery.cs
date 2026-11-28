using System.Collections.Immutable;
using global::Wayland;
using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using XdgOutputUnstable;

namespace SharpMarker.Platform.Wayland;

/// <summary>
/// Output-only discovery on its own dispatch thread while Settings is open. It binds no seat, surface or input device. Each callback gets
/// copied values after the initial syncs and on later output events, including outputs without logical geometry.
/// </summary>
public static class WaylandMonitorDiscovery
{
    private static readonly TimeSpan SyncTimeout = TimeSpan.FromSeconds( 5 );

    public static void Watch( Action<ImmutableArray<ConnectedMonitor>> publish, CancellationToken stop, string? displayName = null )
    {
        try
        {
            WatchConnection( publish, stop, displayName );
        }
        catch ( WaylandException error )
        {
            throw new IOException( error.Message, error );
        }
    }

    private static void WatchConnection( Action<ImmutableArray<ConnectedMonitor>> publish, CancellationToken stop, string? displayName )
    {
        using var display = WaylandDisplay.Connect( displayName, NullLogger.Instance );
        var registry = display.CreateRegistry( );
        using var listener = new Listener( registry );
        registry.Events = listener;
        try
        {
            // The first sync discovers globals; the next receives metadata from the newly bound outputs.
            WaylandProbe.Wait( display, SyncTimeout, stop );
            WaylandProbe.Wait( display, SyncTimeout, stop );
            PublishChanges( display, listener, publish, stop );
        }
        finally
        {
            registry.DestroyProxy( );
        }
    }

    private static void PublishChanges( WaylandDisplay display, Listener listener, Action<ImmutableArray<ConnectedMonitor>> publish,
        CancellationToken stop )
    {
        using var wake = new OwnerCompletionQueue<byte>( static _ => { } );
        using var cancellation = stop.UnsafeRegister( static state => (( OwnerCompletionQueue<byte> ) state!).Post( 0 ), wake );
        while ( !stop.IsCancellationRequested )
        {
            if ( WaylandProbe.DispatchPending( display ) > 0 )
            {
                listener.Dispatched( );
            }

            if ( listener.TakeChange( ) )
            {
                publish( listener.Snapshot( ) );
            }

            if ( display.PrepareRead( ) == 0 && WaylandProbe.ReadOrCancel( display, -1, wake.FileDescriptor ) )
            {
                wake.Acknowledge( );
            }
        }
    }

    private sealed class Listener( WlRegistry registry ) : WlRegistry.IEvents, IDisposable
    {
        private const uint RequiredXdgVersion = 3;

        private readonly Dictionary<uint, WaylandConnection.OutputHost> _outputs = [];

        /// <summary>Each version 1 output's description as last published.</summary>
        private readonly Dictionary<uint, string?> _publishedDescriptions = [];

        /// <summary>Every other output as its last done event left it: values sent after that stay pending until its next done.</summary>
        private readonly Dictionary<uint, ConnectedMonitor> _committed = [];

        private ZxdgOutputManagerV1? _manager;

        private uint _managerId;

        private bool _changed = true;

        internal bool TakeChange( )
        {
            var changed = _changed;
            _changed = false;

            return changed;
        }

        private void Changed( ) => _changed = true;

        /// <summary>
        /// A version 1 output has no done event, so a description its xdg-output sends in a later batch, such as one bound after it, is
        /// published once that batch is dispatched. Every other output still publishes only on its done event.
        /// </summary>
        internal void Dispatched( )
        {
            foreach ( var (name, output) in _outputs )
            {
                if ( IsLegacy( output ) && _publishedDescriptions.GetValueOrDefault( name ) != output.Description )
                {
                    _changed = true;
                }
            }
        }

        private static bool IsLegacy( WaylandConnection.OutputHost output ) => output.Output.Version < OutputEvents.DoneVersion;

        public void OnGlobal( uint name, string @interface, uint version )
        {
            if ( @interface == WaylandInterfaceNames.WlOutput )
            {
                var output = _outputs[name] = new( name, registry.BindGlobal( name, version, WlOutput.BindFactory ), NullLogger.Instance );
                output.Output.Events = new OutputEvents( output, ( ) => Commit( output ) );
                if ( _manager is not null )
                {
                    output.AttachXdgOutput( _manager );
                }

                _changed |= output.Output.Version < OutputEvents.DoneVersion;
            }
            else if ( @interface == WaylandInterfaceNames.ZxdgOutputManagerV1 && version >= RequiredXdgVersion )
            {
                _manager?.Destroy( );
                _manager = registry.BindGlobal( name, version, ZxdgOutputManagerV1.BindFactory );
                _managerId = name;
                foreach ( var output in _outputs.Values )
                {
                    output.AttachXdgOutput( _manager );
                }
            }
        }

        public void OnGlobalRemove( uint name )
        {
            if ( _outputs.Remove( name, out var output ) )
            {
                _publishedDescriptions.Remove( name );
                _committed.Remove( name );
                output.Release( );
                Changed( );
            }

            if ( name == _managerId )
            {
                _manager?.Destroy( );
                _manager = null;
            }
        }

        internal ImmutableArray<ConnectedMonitor> Snapshot( )
        {
            foreach ( var (name, output) in _outputs )
            {
                if ( IsLegacy( output ) )
                {
                    _publishedDescriptions[name] = output.Description;
                }
            }

            return [.. _outputs.Values.Where( output => IsLegacy( output ) || _committed.ContainsKey( output.GlobalId ) ).Select( Published )];
        }

        /// <summary>A version 1 output, which has no done event, as it is now; any other output as its last done event left it.</summary>
        private ConnectedMonitor Published( WaylandConnection.OutputHost output ) => IsLegacy( output ) ? Describe( output ) : _committed[output.GlobalId];

        private void Commit( WaylandConnection.OutputHost output )
        {
            if ( !IsLegacy( output ) )
            {
                _committed[output.GlobalId] = Describe( output );
            }

            Changed( );
        }

        private static ConnectedMonitor Describe( WaylandConnection.OutputHost output )
        {
            var logical = output.Committed?.Logical;
            var native = output.Committed?.OrientedMode;
            var scale = output.Scale ?? 1;
            if ( logical is { Width: > 0 } bounds && native is { } mode )
            {
                scale = mode.Width / ( double ) bounds.Width;
            }

            return new( output.GlobalId, output.Committed?.Name, output.Make, output.Model,
                new( logical?.X ?? 0, logical?.Y ?? 0, (logical?.X ?? 0) + (logical?.Width ?? 0), (logical?.Y ?? 0) + (logical?.Height ?? 0) ) )
            {
                Description = output.Description,
                Scale = scale,
                HasLogicalGeometry = logical is not null
            };
        }

        public void Dispose( )
        {
            foreach ( var output in _outputs.Values )
            {
                output.Release( );
            }

            _manager?.Destroy( );
        }
    }

    private sealed class OutputEvents( WaylandConnection.OutputHost output, Action changed ) : WlOutput.IEvents
    {
        internal const int DoneVersion = 2;

        public void OnGeometry( int x, int y, int physicalWidth, int physicalHeight, WlOutput.SubpixelEnum subpixel, string make, string model,
            WlOutput.TransformEnum transform )
        {
            output.Make = make;
            output.Model = model;
            output.Geometry.SetTransform( transform );
            if ( output.Output.Version < DoneVersion )
            {
                changed( );
            }
        }

        public void OnMode( WlOutput.ModeEnum flags, int width, int height, int refresh )
        {
            if ( (flags & WlOutput.ModeEnum.Current) != 0 )
            {
                output.Geometry.SetCurrentMode( width, height, refresh );
            }
        }

        public void OnDone( )
        {
            output.Geometry.Commit( );
            changed( );
        }

        public void OnScale( int factor ) => output.Scale = factor;

        public void OnName( string name ) => output.Geometry.SetOutputName( name );

        public void OnDescription( string description ) => output.Description = description;
    }
}
