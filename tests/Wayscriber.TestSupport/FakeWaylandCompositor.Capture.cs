using System.Buffers.Binary;

namespace Wayscriber.TestSupport;

/// <summary>How the fake answers one capture protocol.</summary>
internal enum FakeCaptureOutcome
{
    /// <summary>The frame is ready.</summary>
    Ready,

    /// <summary>The frame fails.</summary>
    Failed,

    /// <summary>An ext session stops before its constraints; for wlr, the frame fails.</summary>
    Stopped,

    /// <summary>The frame waits until <see cref="FakeWaylandCompositor.ReleaseCaptures"/>.</summary>
    Withheld,

    /// <summary>An ext frame's constraints change once: a new batch, then the frame fails with buffer_constraints; the next frame is ready.</summary>
    Renegotiate,

    /// <summary>The compositor sends ready before any buffer has been attached or copied.</summary>
    PrematureReady
}

/// <summary>
/// What one capture protocol reports: the outcome, the buffer size in buffer coordinates, the shm formats it offers, the transform the
/// ext frame reports, and wlr's stride and y-invert flag.
/// </summary>
internal sealed record FakeCapture(
    FakeCaptureOutcome Outcome = FakeCaptureOutcome.Ready,
    int Width = 400,
    int Height = 240,
    uint[]? Formats = null,
    uint Transform = 0,
    int? Stride = null,
    bool YInvert = false )
{
    public uint[] Offered => Formats ?? [1];
}

/// <summary>
/// ext-image-copy-capture-v1 with output sources, and wlr-screencopy-unstable-v1 at the version the client bound. These are scripted event
/// sequences only: the fake writes no pixels into the capture buffers.
/// </summary>
internal sealed partial class FakeWaylandCompositor
{
    private readonly List<(uint Frame, bool Ext)> _withheldCaptures = [];

    private readonly Dictionary<uint, uint> _frameSessions = [];

    private bool _renegotiated;

    private volatile FakeCapture _ext = new( );

    private volatile FakeCapture _wlr = new( );

    public FakeCapture Ext
    {
        get => _ext;
        set => _ext = value;
    }

    public FakeCapture Wlr
    {
        get => _wlr;
        set => _wlr = value;
    }

    /// <summary>Answers every withheld capture frame, before the reply to the next roundtrip.</summary>
    public void ReleaseCaptures( bool ready ) => _posted.Enqueue( ( ) =>
    {
        foreach ( var (frame, ext) in _withheldCaptures )
        {
            if ( _objects.ContainsKey( frame ) )
            {
                Answer( frame, ext, ready );
            }
        }

        _withheldCaptures.Clear( );
    } );

    private bool HandleCaptureRequest( uint sender, string request, ReadOnlySpan<byte> args )
    {
        switch ( request )
        {
            case "ext_output_image_capture_source_manager_v1/0": // create_source
                Record( "ext.create_source" );
                Create( args, "ext_image_capture_source_v1" );

                return true;
            case "ext_image_copy_capture_manager_v1/0": // create_session
                Record( "ext.create_session" );
                var session = Create( args, "ext_image_copy_capture_session_v1" );
                Constraints( session );

                return true;
            case "ext_image_copy_capture_session_v1/0": // create_frame
                _frameSessions[Create( args, "ext_image_copy_capture_frame_v1" )] = sender;

                return true;
            case "ext_image_copy_capture_frame_v1/1": // attach_buffer
                Record( "ext.attach_buffer" );

                return true;
            case "ext_image_copy_capture_frame_v1/2": // damage_buffer
                return true;
            case "ext_image_copy_capture_frame_v1/3": // capture
                Record( "ext.capture" );
                Capture( sender, true );

                return true;
            case "zwlr_screencopy_manager_v1/0": // capture_output
                Record( "wlr.capture_output overlay_cursor=" + BinaryPrimitives.ReadInt32LittleEndian( args[4..] ) );
                WlrBuffer( Create( args, "zwlr_screencopy_frame_v1" ) );

                return true;
            case "zwlr_screencopy_frame_v1/0" or "zwlr_screencopy_frame_v1/2": // copy, copy_with_damage
                Record( "wlr.copy" );
                Capture( sender, false );

                return true;
            case "ext_image_capture_source_v1/0"
                or "ext_image_copy_capture_session_v1/1"
                or "ext_image_copy_capture_frame_v1/0"
                or "zwlr_screencopy_frame_v1/1": // destroy
                Record( request[..request.IndexOf( '/', StringComparison.Ordinal )] + ".destroy" );
                Destroy( sender );

                return true;
            case "ext_output_image_capture_source_manager_v1/1" or "ext_image_copy_capture_manager_v1/2" or "zwlr_screencopy_manager_v1/2":
                return true;
            default:
                return false;
        }
    }

    /// <summary>A new ext session's constraints: buffer size, each shm format, done; or stopped before any.</summary>
    private void Constraints( uint session )
    {
        var script = Ext;
        if ( script.Outcome == FakeCaptureOutcome.Stopped )
        {
            Send( session, 5 );

            return;
        }

        Send( session, 0, U32( ( uint ) script.Width ), U32( ( uint ) script.Height ) );
        foreach ( var format in script.Offered )
        {
            Send( session, 1, U32( format ) );
        }

        Send( session, 4 );
    }

    /// <summary>A new wlr frame's buffer description for each format, then buffer_done.</summary>
    /// <summary>The version the client bound wlr-screencopy at; its frames share it.</summary>
    private uint _screencopyVersion;

    private void WlrBuffer( uint frame )
    {
        var script = Wlr;
        if ( script.Outcome == FakeCaptureOutcome.PrematureReady )
        {
            Send( frame, 2, U32( 0 ), U32( 0 ), U32( 0 ) );

            return;
        }

        foreach ( var format in script.Offered )
        {
            Send( frame, 0, U32( format ), U32( ( uint ) script.Width ), U32( ( uint ) script.Height ), U32( ( uint ) (script.Stride ?? script.Width * 4) ) );
        }

        // buffer_done arrives from version 3; an earlier frame is copied after its one buffer event.
        if ( _screencopyVersion >= 3 )
        {
            Send( frame, 6 );
        }
    }

    private void Capture( uint frame, bool ext )
    {
        var outcome = (ext ? Ext : Wlr).Outcome;
        if ( outcome == FakeCaptureOutcome.Withheld )
        {
            _withheldCaptures.Add( (frame, ext) );

            return;
        }

        if ( ext && outcome == FakeCaptureOutcome.Renegotiate && !_renegotiated )
        {
            _renegotiated = true;
            Constraints( _frameSessions[frame] );
            Send( frame, 4, U32( 1 ) );

            return;
        }

        Answer( frame, ext, outcome is FakeCaptureOutcome.Ready or FakeCaptureOutcome.Renegotiate );
    }

    private void Answer( uint frame, bool ext, bool ready )
    {
        if ( ext )
        {
            if ( ready )
            {
                Send( frame, 0, U32( Ext.Transform ) );
                Send( frame, 3 );
            }
            else
            {
                Send( frame, 4, U32( Ext.Outcome == FakeCaptureOutcome.Stopped ? 2u : 0u ) );
            }

            return;
        }

        if ( ready )
        {
            Send( frame, 1, U32( Wlr.YInvert ? 1u : 0u ) );
            Send( frame, 2, U32( 0 ), U32( 0 ), U32( 0 ) );
        }
        else
        {
            Send( frame, 3 );
        }
    }
}
