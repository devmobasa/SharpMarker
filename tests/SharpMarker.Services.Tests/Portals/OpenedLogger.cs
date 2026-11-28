using SharpMarker.Services.Portals;

namespace SharpMarker.Services.Tests;

/// <summary>Notices when a portal request handle is open, so a test can move the clock only once the request waits for the person.</summary>
internal sealed class OpenedLogger : Microsoft.Extensions.Logging.ILogger
{
    internal TaskCompletionSource Opened { get; } = new( TaskCreationOptions.RunContinuationsAsynchronously );

    private string _lastMessage = "No portal message was received.";

    internal async Task WaitForOpenAsync( Task<PortalFolderResult> operation, CancellationToken stop )
    {
        await Task
            .WhenAny( Opened.Task, operation )
            .WaitAsync( stop );

        if ( operation.IsCompleted )
        {
            var result = await operation;
            var failure = result.Failure?.Diagnostic ?? "The operation finished without an open request.";
            Assert.Fail( $"Portal startup completed before client readiness: {failure}\nLast portal message: {Volatile.Read( ref _lastMessage )}" );
        }

        await Opened.Task.WaitAsync( stop );
    }

    public IDisposable? BeginScope<TState>( TState state ) where TState : notnull => null;

    public bool IsEnabled( Microsoft.Extensions.Logging.LogLevel logLevel ) => true;

    public void Log<TState>( Microsoft.Extensions.Logging.LogLevel logLevel, Microsoft.Extensions.Logging.EventId eventId, TState state,
        Exception? exception, Func<TState, Exception?, string> formatter )
    {
        var message = formatter( state, exception );
        Volatile.Write( ref _lastMessage, message );
        if ( message.Contains( "is open", StringComparison.Ordinal ) )
        {
            Opened.TrySetResult( );
        }
    }
}
