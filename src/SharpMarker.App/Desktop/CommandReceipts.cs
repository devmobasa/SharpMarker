using System.Collections.Immutable;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Services;
using SharpMarker.Services.Diagnostics;

namespace SharpMarker.App;

/// <summary>
/// The log of received commands the command history reports, and the receipt of the one being handled now. The desktop integration records
/// what the tray, the portal shortcuts and the activation socket deliver; the showing lifecycle records the refusals of the commands it runs
/// or queues for a showing, and hands each queued command its receipt again when the showing runs it.
/// </summary>
internal sealed class CommandReceipts( OwnerContext context )
{
    /// <summary>What the log says for a request whose name cannot be a command's.</summary>
    private const string UnnamedCommand = "unknown";

    private readonly ReceivedCommandRing _received = new( );

    private readonly InteractionController _controller = context.Controller;

    private readonly TimeProvider _time = context.Time;

    private readonly IOwnerHost _host = context.Host;

    /// <summary>
    /// The receipt of the received command being handled now, which a refusal is recorded against; 0 outside one. The showing lifecycle sets
    /// it while it runs the commands a showing queued.
    /// </summary>
    internal ulong Receiving { get; set; }

    /// <summary>Records a command as it arrives and makes it the one being handled now.</summary>
    internal void Receive( ReceivedCommandSource source, string command ) => Receiving = _received.Add( _time.GetUtcNow( ), source, command, null );

    /// <summary>
    /// Records a command sent with <c>--do</c> by its name alone, never its value. What cannot be a command's name, such as text or a path
    /// given in its place, is not kept either.
    /// </summary>
    internal void ReceiveRemote( string command ) =>
        Receive( ReceivedCommandSource.ActivationSocket, IsCommandName( command ) ? command : UnnamedCommand );

    /// <summary>Records the refusal of a command sent with <c>--do</c> and answers it.</summary>
    /// <param name="name">The command that read the request's value, or null when the request was refused before one did.</param>
    internal void Refuse( RemoteAsked received, RemoteCommandReply reply, string? name = null )
    {
        RefuseReceipt( RefusalReason( received.Request, reply, name ) );
        received.Complete( reply );
    }

    /// <summary>
    /// The words of the reply, which may repeat a value once a command has read it. The receipt then says why the command is refused without one.
    /// </summary>
    private string RefusalReason( RemoteCommandRequest request, RemoteCommandReply reply, string? name )
    {
        if ( reply.Code == RemoteReplyCode.UnknownCommand )
        {
            return RefusalText( ReceivedCommandRefusal.UnknownCommand );
        }

        if ( reply.Code == RemoteReplyCode.Unavailable )
        {
            return RefusalText( ReceivedCommandRefusal.CallerLeft );
        }

        var reason = name is null || request.Value is null ? reply.Message : _controller.ExternalCommandRefusal( name );

        return reason ?? RefusalText( ReceivedCommandRefusal.ValueRefused );
    }

    private static bool IsCommandName( string text ) =>
        text.Length <= ControlRequest.MaximumCommandBytes && text.All( character => char.IsAsciiLetterOrDigit( character ) || character is '_' or '-' or '.' );

    internal void RefuseReceipt( ReceivedCommandRefusal reason ) => _received.Refuse( Receiving, _host.LanguageText.Report.CommandRefusal( reason ) );

    /// <summary>Records a refusal of the received command being handled now, in the words the overlay would show it with.</summary>
    internal void RefuseReceipt( string reason ) => _received.Refuse( Receiving, reason );

    /// <summary>Records a refusal of the command received as <paramref name="receipt"/>, such as one queued for a showing that never ran it.</summary>
    internal void RefuseReceipt( ulong receipt, string reason ) => _received.Refuse( receipt, reason );

    /// <summary>The words the command history records <paramref name="reason"/> in.</summary>
    internal string RefusalText( ReceivedCommandRefusal reason ) => _host.LanguageText.Report.CommandRefusal( reason );

    internal void ObserveCommandRefusal( string name, object? value = null )
    {
        if ( Receiving == 0 )
        {
            return;
        }

        var availability = _controller.Availability( name, value );
        if ( !availability.Available )
        {
            _received.Refuse( Receiving, availability.Text ?? _controller.UiText.Refusals.Reasons[availability.Reason] );
        }
    }

    internal ImmutableArray<ReceivedCommand> Snapshot( ) => _received.Snapshot( );

    internal void Clear( ) => _received.Clear( );
}
