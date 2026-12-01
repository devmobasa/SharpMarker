using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Net.Sockets;
using System.Text;

namespace SharpMarker.TestSupport;

internal sealed partial class FakeWaylandCompositor
{
    /// <summary>The requests of an overlay's surface, buffers and seat.</summary>
    private void HandleSurfaceRequest( uint sender, string request, ReadOnlySpan<byte> args )
    {
        if ( RecordSurfaceState( request, args ) )
        {
            return;
        }

        switch ( request )
        {
            case "wl_compositor/0": // create_surface
                _surfaces[Create( args, "wl_surface" )] = new SurfaceState( );

                break;
            case "wl_compositor/1": // create_region
                Create( args, "wl_region" );

                break;
            case "wl_surface/1": // attach
                var buffer = BinaryPrimitives.ReadUInt32LittleEndian( args );
                _surfaces[sender].Buffer = buffer;
                _surfaces[sender].Attached = buffer == 0 ? SurfaceAttachment.Nothing : SurfaceAttachment.Buffer;
                Record( buffer == 0 ? "wl_surface.attach null" : "wl_surface.attach buffer" );

                break;
            case "wl_surface/3": // frame
                Record( "wl_surface.frame" );
                _surfaces[sender]
                    .FrameCallbacks.Add( Create( args, "wl_callback" ) );

                break;
            case "wl_surface/6": // commit
                Record( "wl_surface.commit" );
                Commit( sender );

                break;
            case "wl_surface/7" or "wl_surface/8" or "wl_surface/9":
                // damage, set_opaque_region, set_input_region, set_buffer_transform, set_buffer_scale, damage_buffer
                break;
            case "wl_region/1" or "wl_region/2":
                UpdateRegion( sender, request.EndsWith( "/1", StringComparison.Ordinal ), args );

                break;
            case "wl_shm/0": // create_pool; its descriptor arrives out of band and is not received
                Record( "wl_shm.create_pool" );
                Create( args, "wl_shm_pool" );

                break;
            case "wl_shm_pool/0": // create_buffer
                Create( args, "wl_buffer" );

                break;
            case "wl_shm_pool/2": // resize
                break;
            case "zwlr_layer_shell_v1/0": // get_layer_surface
                var output = BinaryPrimitives.ReadUInt32LittleEndian( args[8..] );
                Record( "layer output " + (output == 0 ? "null" : _outputs[output].Name) );
                var layerSurface = Create( args, "zwlr_layer_surface_v1" );
                var surface = BinaryPrimitives.ReadUInt32LittleEndian( args[4..] );
                if ( output != 0 )
                {
                    _roleOutputs[surface] = _outputs[output];
                }

                _layerSurfaces[surface] = layerSurface;
                _layerSurface = surface;

                break;
            case "zwlr_layer_surface_v1/4": // set_keyboard_interactivity
                var interactivity = BinaryPrimitives.ReadUInt32LittleEndian( args ) switch
                {
                    0 => "none",
                    1 => "exclusive",
                    2 => "on_demand",
                    var other => other.ToString( System.Globalization.CultureInfo.InvariantCulture ),
                };

                Record( $"zwlr_layer_surface_v1.set_keyboard_interactivity {interactivity}" );

                break;
            case "zwlr_layer_surface_v1/6":
                Record( "ack_serial " + BinaryPrimitives.ReadUInt32LittleEndian( args ) );
                Record( "ack_configure" );

                break;
            case "zwlr_layer_surface_v1/0" or "zwlr_layer_surface_v1/3" or "zwlr_layer_surface_v1/8":
                // set_size, set_anchor, set_exclusive_zone, set_margin, ack_configure, set_layer
                break;
            case "wl_seat/0" or "wl_seat/1" or "wl_seat/2":
                GetDevice( request, args );

                break;
            case "wl_pointer/0": // set_cursor
                Record( "wl_pointer.set_cursor " + CursorSurface( args ) );

                break;
            case "wl_surface/0"
                or "wl_region/0"
                or "wl_shm_pool/1"
                or "wl_buffer/0"
                or "zwlr_layer_surface_v1/7"
                or "zwlr_layer_shell_v1/1"
                or "wl_seat/3"
                or "wl_pointer/1"
                or "wl_keyboard/0"
                or "wl_touch/0"
                or "wl_shm/1"
                or "wp_fractional_scale_manager_v1/0"
                or "wp_viewporter/0":
                // destroy or release
                Destroy( sender );

                break;
            default:
                throw new InvalidOperationException( $"Unexpected request {request} on object {sender}." );
        }
    }

    /// <summary>A seat's device: <c>get_pointer</c>, <c>get_keyboard</c>, which is sent its keymap, or <c>get_touch</c>.</summary>
    private void GetDevice( string request, ReadOnlySpan<byte> args )
    {
        if ( request == "wl_seat/0" )
        {
            _pointer = Create( args, "wl_pointer" );
        }
        else if ( request == "wl_seat/2" )
        {
            _touch = Create( args, "wl_touch" );
            Record( "get_touch" );
        }
        else
        {
            _keyboard = Create( args, "wl_keyboard" );
            lock ( _sendLock )
            {
                DescriptorSender.SendKeymap( _client ?? throw new InvalidOperationException( "No client." ), _keyboard );
            }
        }
    }

    /// <summary>
    /// Applies a surface commit: a buffer maps it, a null attachment unmaps it, and the first commit of an unmapped
    /// surface without a buffer asks for a configure, as layer-shell does. Frame callbacks are answered at once.
    /// </summary>
    private void Commit( uint surface )
    {
        var state = _surfaces[surface];
        switch ( state.Attached )
        {
            case SurfaceAttachment.Buffer:
                state.Role = SurfaceRole.Mapped;

                // This fixture never reads shared memory; release a committed buffer immediately.
                Send( state.Buffer, 0 );

                break;
            case SurfaceAttachment.Nothing:
                state.Role = SurfaceRole.Unconfigured;
                state.WasUnmapped = true;

                break;
            default:
                if ( state.Role == SurfaceRole.Unconfigured && !(WithholdRemapConfigure && state.WasUnmapped) &&
                     _layerSurfaces.TryGetValue( surface, out var layerSurface ) )
                {
                    state.Role = SurfaceRole.Configured;
                    var size = ConfigureSize( surface );
                    Send( layerSurface, 0, U32( NextSerial( ) ), U32( ( uint ) size.Width ), U32( ( uint ) size.Height ) );
                }
                else if ( state.Role == SurfaceRole.Unconfigured &&
                          _xdgSurfaces.TryGetValue( surface, out var xdgSurface ) &&
                          _xdgToplevels.TryGetValue( xdgSurface, out var top ) )
                {
                    state.Role = SurfaceRole.Configured;
                    Send( top, 0, I32( SurfaceSize.Width ), I32( SurfaceSize.Height ), U32( 0 ) );
                    Send( xdgSurface, 0, U32( NextSerial( ) ) );
                }

                break;
        }

        state.Attached = SurfaceAttachment.Unchanged;
        if ( SendFrameCallbacks )
        {
            AnswerFrameCallbacks( state.FrameCallbacks, state.FrameCallbacks.Count );
        }

        AnswerFeedback( state );
    }

    /// <summary>Answers the overlay surface's oldest held frame callback, as a compositor answers an older frame's after a newer commit.</summary>
    public void AnswerOldestFrameCallback( ) => _posted.Enqueue( ( ) => AnswerFrameCallbacks( _surfaces[RequireOverlaySurface( )].FrameCallbacks, 1 ) );

    private void AnswerFrameCallbacks( List<uint> callbacks, int count )
    {
        foreach ( var callback in callbacks.Take( count ) )
        {
            Send( callback, 0, U32( 0 ) );
            Destroy( callback );
        }

        callbacks.RemoveRange( 0, count );
    }

    /// <summary>Answers the feedback requested for the committed content, after its frame callbacks, as compositors usually do.</summary>
    private void AnswerFeedback( SurfaceState state )
    {
        foreach ( var feedback in state.Feedback )
        {
            if ( Presentation == FakePresentation.Withheld )
            {
                _withheldFeedback.Add( feedback );

                continue;
            }

            AnswerFeedback( feedback, Presentation == FakePresentation.Presented );
        }

        state.Feedback.Clear( );
    }

    private void AnswerFeedback( uint feedback, bool presented )
    {
        if ( presented )
        {
            var now = System.Diagnostics.Stopwatch.GetTimestamp( );
            Send( feedback, 1, U32( 0 ), U32( ( uint ) (now / System.Diagnostics.Stopwatch.Frequency) ), U32( 0 ), U32( 16_666_667 ),
                U32( 0 ), U32( 1 ), U32( 1 ) );
        }
        else
        {
            Send( feedback, 2 );
        }

        Destroy( feedback );
    }

    private void UpdateRegion( uint sender, bool add, ReadOnlySpan<byte> args )
    {
        var x = BinaryPrimitives.ReadInt32LittleEndian( args );
        var y = BinaryPrimitives.ReadInt32LittleEndian( args[4..] );
        var width = BinaryPrimitives.ReadInt32LittleEndian( args[8..] );
        var height = BinaryPrimitives.ReadInt32LittleEndian( args[12..] );
        if ( width <= 0 || height <= 0 )
        {
            return;
        }

        if ( !_regions.TryGetValue( sender, out var rectangles ) )
        {
            rectangles = [];
            _regions[sender] = rectangles;
        }

        if ( add )
        {
            rectangles.Add( (x, y, width, height) );

            return;
        }

        var remaining = new List<(int X, int Y, int Width, int Height)>( );
        foreach ( var rectangle in rectangles )
        {
            var left = Math.Max( x, rectangle.X );
            var top = Math.Max( y, rectangle.Y );
            var right = Math.Min( x + width, rectangle.X + rectangle.Width );
            var bottom = Math.Min( y + height, rectangle.Y + rectangle.Height );
            if ( left >= right || top >= bottom )
            {
                remaining.Add( rectangle );

                continue;
            }

            if ( rectangle.Y < top )
            {
                remaining.Add( (rectangle.X, rectangle.Y, rectangle.Width, top - rectangle.Y) );
            }

            if ( bottom < rectangle.Y + rectangle.Height )
            {
                remaining.Add( (rectangle.X, bottom, rectangle.Width, rectangle.Y + rectangle.Height - bottom) );
            }

            if ( rectangle.X < left )
            {
                remaining.Add( (rectangle.X, top, left - rectangle.X, bottom - top) );
            }

            if ( right < rectangle.X + rectangle.Width )
            {
                remaining.Add( (right, top, rectangle.X + rectangle.Width - right, bottom - top) );
            }
        }

        _regions[sender] = remaining;
    }

    private bool HandleExtendedRequest( uint sender, string request, ReadOnlySpan<byte> args )
    {
        if ( HandleTabletCursorRequest( sender, request, args ) )
        {
            return true;
        }

        switch ( request )
        {
            case "xdg_wm_base/2":
                _xdgRoleSurface = BinaryPrimitives.ReadUInt32LittleEndian( args[4..] );
                _xdgSurfaces[_xdgRoleSurface] = Create( args, "xdg_surface" );

                break;
            case "xdg_surface/1":
                _xdgToplevels[sender] = Create( args, "xdg_toplevel" );

                break;
            case "xdg_surface/4":
                Record( "xdg_surface.ack_configure" );

                break;
            case "xdg_wm_base/3":
                Record( "pong " + BinaryPrimitives.ReadUInt32LittleEndian( args ) );

                break;
            case "xdg_activation_v1/2":
                Record( "activation token" );

                break;
            case "xdg_surface/3":
                Record( $"geometry {BinaryPrimitives.ReadInt32LittleEndian( args )},{BinaryPrimitives.ReadInt32LittleEndian( args[4..] )}," +
                        $"{BinaryPrimitives.ReadInt32LittleEndian( args[8..] )},{BinaryPrimitives.ReadInt32LittleEndian( args[12..] )}" );

                break;
            case "xdg_toplevel/9":
                Record( "maximized" );

                break;
            case "xdg_toplevel/11":
                var fullscreen = BinaryPrimitives.ReadUInt32LittleEndian( args );
                Record( "fullscreen output " + (fullscreen == 0 ? "null" : _outputs[fullscreen].Name) );

                break;
            case "xdg_toplevel/2" or "xdg_toplevel/3" or "xdg_toplevel/7" or "xdg_toplevel/8":
                break;
            case "wp_cursor_shape_manager_v1/1":
                Create( args, "wp_cursor_shape_device_v1" );

                break;
            case "wp_cursor_shape_device_v1/1":
                Record( $"wp_cursor_shape_device_v1.set_shape serial={BinaryPrimitives.ReadUInt32LittleEndian( args )}" +
                        $" shape={BinaryPrimitives.ReadUInt32LittleEndian( args[4..] )}" );

                break;
            case "zwp_text_input_manager_v3/1":
                _textInput = Create( args, "zwp_text_input_v3" );

                break;
            case "zwp_text_input_v3/1":
                Record( "zwp_text_input_v3.enable" );

                break;
            case "zwp_text_input_v3/2":
                Record( "zwp_text_input_v3.disable" );

                break;
            case "zwp_text_input_v3/3":
                Record( "zwp_text_input_v3.set_surrounding_text" );
                var length = BinaryPrimitives.ReadInt32LittleEndian( args );
                var surrounding = System.Text.Encoding.UTF8.GetString( args.Slice( 4, length - 1 ) );
                SurroundingTexts.Enqueue( surrounding );
                var offsets = 4 + ((length + 3) & ~3);
                SurroundingStates.Enqueue( (surrounding, BinaryPrimitives.ReadInt32LittleEndian( args[offsets..] ),
                    BinaryPrimitives.ReadInt32LittleEndian( args[(offsets + 4)..] )) );

                break;
            case "zwp_text_input_v3/6":
                CursorRectangles.Enqueue( (BinaryPrimitives.ReadInt32LittleEndian( args ), BinaryPrimitives.ReadInt32LittleEndian( args[4..] ),
                    BinaryPrimitives.ReadInt32LittleEndian( args[8..] ), BinaryPrimitives.ReadInt32LittleEndian( args[12..] )) );
                Record( request );

                break;
            case "zwp_text_input_v3/4" or "zwp_text_input_v3/5":
                Record( request );

                break;
            case "zwp_text_input_v3/7":
                Record( "zwp_text_input_v3.commit" );

                break;
            case "xdg_wm_base/0"
                or "xdg_surface/0"
                or "xdg_toplevel/0"
                or "xdg_activation_v1/0"
                or "wp_cursor_shape_manager_v1/0"
                or "wp_cursor_shape_device_v1/0"
                or "zwp_text_input_manager_v3/0"
                or "zwp_text_input_v3/0":
                Destroy( sender );

                break;
            default:
                return false;
        }

        return true;
    }

    /// <summary>Whether <c>wl_pointer.set_cursor</c> gives a surface or hides the pointer with null.</summary>
    private static string CursorSurface( ReadOnlySpan<byte> args ) => BinaryPrimitives.ReadUInt32LittleEndian( args[4..] ) == 0 ? "null" : "surface";

    internal uint Create( ReadOnlySpan<byte> args, string @interface )
    {
        var id = BinaryPrimitives.ReadUInt32LittleEndian( args );
        _objects[id] = @interface;

        return id;
    }
}
