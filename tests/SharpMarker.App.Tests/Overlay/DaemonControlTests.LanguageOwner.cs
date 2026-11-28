using System.Collections.Concurrent;

namespace SharpMarker.App.Tests;

public sealed partial class DaemonControlTests
{
    /// <summary>Keeps the application's native contexts and all owner actions on one thread while bus clients await replies.</summary>
    private sealed class LanguageOwner : IAsyncDisposable
    {
        private readonly BlockingCollection<Action<Daemon>> _commands = [];

        private readonly TaskCompletionSource _ready = new( TaskCreationOptions.RunContinuationsAsynchronously );

        private readonly TaskCompletionSource _finished = new( TaskCreationOptions.RunContinuationsAsynchronously );

        internal LanguageOwner( Func<Daemon> create )
        {
            var thread = new Thread( ( ) => RunOwner( create ) ) { IsBackground = true };
            thread.Start( );
        }

        internal async Task Run( Action<Daemon> action )
        {
            await _ready.Task.WaitAsync( TestContext.Current.CancellationToken );
            var completion = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
            _commands.Add( owner =>
            {
                try
                {
                    action( owner );
                    completion.SetResult( );
                }
                catch ( Exception error )
                {
                    completion.SetException( error );
                }
            } );

            await completion.Task.WaitAsync( TestContext.Current.CancellationToken );
        }

        private void RunOwner( Func<Daemon> create )
        {
            try
            {
                using ( var owner = create( ) )
                {
                    _ready.SetResult( );
                    foreach ( var command in _commands.GetConsumingEnumerable( ) )
                    {
                        command( owner );
                    }
                }

                _finished.SetResult( );
            }
            catch ( Exception error )
            {
                _ready.TrySetException( error );
                _finished.SetException( error );
            }
        }

        public async ValueTask DisposeAsync( )
        {
            _commands.CompleteAdding( );
            await _finished.Task;
            _commands.Dispose( );
        }
    }
}
