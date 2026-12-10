using System.Buffers.Binary;
using System.Net.Sockets;
using System.Text;

namespace SharpMarker.Services;

internal sealed partial class ActivationListener
{
    private async Task<byte> ReplyFor( ControlRequest request, bool daemon, ControlDispatchDeadline deadline, bool waitForClose )
    {
        if ( !daemon )
        {
            return ActiveOnlyReply;
        }

        var dispatched = await _control!( request, deadline )
            .WaitAsync( waitForClose ? CancellationToken.None : deadline.Token )
            .ConfigureAwait( false );

        if ( !dispatched )
        {
            return request.Control == DaemonControl.ExecuteCommand ? RejectedCommand : StoppingReply;
        }

        if ( waitForClose )
        {
            await _endpointClosed.Task
                .ConfigureAwait( false );
        }

        return ( byte ) request.Control;
    }

    private const byte RejectedCommand = ( byte ) 'R';

    private const int CommandHeaderBytes = 2;

    private const int TimedFrameBytes = 9;

    private static readonly UTF8Encoding CommandEncoding = new( false, true );

    private static async Task<ControlRequest?> ReadCommand( Socket client, CancellationToken deadline )
    {
        var size = new byte[1];
        if ( !await ReceiveAll( client, size, deadline )
                 .ConfigureAwait( false ) || size[0] is 0 or > ControlRequest.MaximumCommandBytes )
        {
            return null;
        }

        var payload = new byte[size[0]];
        if ( !await ReceiveAll( client, payload, deadline )
                 .ConfigureAwait( false ) )
        {
            return null;
        }

        try
        {
            return new( DaemonControl.ExecuteCommand, 0, CommandEncoding.GetString( payload ) );
        }
        catch ( DecoderFallbackException )
        {
            return null;
        }
    }

    private static byte[] WriteFrame( ControlRequest request )
    {
        if ( request.Control == DaemonControl.ExecuteCommand )
        {
            return WriteCommand( request.CommandName );
        }

        var frame = new byte[ControlRequest.CarriesTime( request.Control ) ? TimedFrameBytes : 1];
        frame[0] = ( byte ) request.Control;
        if ( ControlRequest.CarriesTime( request.Control ) )
        {
            BinaryPrimitives.WriteInt64LittleEndian( frame.AsSpan( 1 ), request.ClientTime );
        }

        return frame;
    }

    private static byte[] WriteCommand( string? name )
    {
        if ( name is null || CommandEncoding.GetByteCount( name ) is 0 or > ControlRequest.MaximumCommandBytes )
        {
            throw new ArgumentException( $"A daemon command requires 1–{ControlRequest.MaximumCommandBytes} UTF-8 bytes.", nameof( name ) );
        }

        var payload = CommandEncoding.GetBytes( name );
        var frame = new byte[CommandHeaderBytes + payload.Length];
        frame[0] = ( byte ) DaemonControl.ExecuteCommand;
        frame[1] = ( byte ) payload.Length;
        payload.CopyTo( frame, CommandHeaderBytes );

        return frame;
    }

    internal static string CommandFailure( string? name ) =>
        "The running Wayscriber instance did not accept command '" + name + "'. Restart the daemon after an update and check --list-commands.";

    private static string RequestFailure( ControlRequest request, string fallback )
    {
        if ( request.Control == DaemonControl.ExecuteCommand )
        {
            return CommandFailure( request.CommandName );
        }

        return fallback;
    }
}
