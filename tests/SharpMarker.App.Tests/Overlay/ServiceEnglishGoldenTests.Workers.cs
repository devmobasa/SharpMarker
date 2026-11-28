using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed partial class ServiceEnglishGoldenTests
{
    private static async Task Workers( StringBuilder rows )
    {
        foreach ( var outcome in new[] { "failure", "timeout", "canceled", "admission" } )
        {
            var s = Scenario.Start( ).Command( CommandNames.SaveCanvasPng );
            var request = Assert.Single( s.Effects.OfType<ExportCanvas>( ) );
            var posted = new TaskCompletionSource<OperationCompletion>( TaskCreationOptions.RunContinuationsAsynchronously );
            using var workers = new OperationWorkers( result =>
            {
                using ( result )
                {
                    posted.TrySetResult( (( ServiceCompleted ) result).Take( ) );
                }
            }, NullLogger.Instance );

            if ( outcome == "admission" )
            {
                workers.Dispose( );
            }

            workers.Start<OperationMessage>( request.Operation, async stop =>
            {
                if ( outcome == "failure" )
                {
                    throw new IOException( "Golden worker failure" );
                }

                if ( outcome == "timeout" )
                {
                    throw new OperationCanceledException( );
                }

                await Task.Delay( Timeout.InfiniteTimeSpan, stop );

                return new OperationMessage( "Unexpected success" );
            } );

            if ( outcome == "canceled" )
            {
                workers.Cancel( request.Operation );
            }

            using var completion = await posted.Task.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );
            s.Complete( request.Operation, completion );
            rows.AppendLine( $"Worker {outcome} | {s.App.State.Notices.Text}" );
        }
    }
}
