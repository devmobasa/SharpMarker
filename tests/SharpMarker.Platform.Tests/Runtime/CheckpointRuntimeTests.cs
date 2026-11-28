using System.Collections.Immutable;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.Rendering;
using SharpMarker.TestSupport;
using LogLevel = Microsoft.Extensions.Logging.LogLevel;

namespace SharpMarker.Platform.Tests;

[Collection( "Native environment" )]
public sealed partial class CheckpointRuntimeTests
{
    private sealed class ThrowingLogger : ILogger
    {
        private bool _thrown;

        public IDisposable? BeginScope<TState>( TState state ) where TState : notnull => null;

        public bool IsEnabled( LogLevel level ) => true;

        public void Log<TState>( LogLevel level, EventId id, TState state, Exception? exception, Func<TState, Exception?, string> formatter )
        {
            if ( !_thrown )
            {
                _thrown = true;

                throw new InvalidOperationException( "A programming error must propagate." );
            }
        }
    }

    private sealed class CaptureRequestSurface( Effect request ) : ISurface
    {
        public SurfaceId Id => new( "sharp-capture-proof" );

        public SurfaceTraits Traits => SurfaceTraits.AcceptsKeys;

        public bool WantsKeys => true;

        public bool Contains( Point2 point ) => false;

        public Claim ClaimPointer( Point2 point, MouseButton? button ) => Claim.None;

        public long? NextDeadline( long now ) => null;

        public Outcome Handle( InputEvent input ) => input is KeyEvent { Pressed: true } ? Outcome.With( request ) : Outcome.Ignored;

        public void Build( DisplayListBuilder builder, LayoutContext layout )
        {
        }
    }

    private sealed class FailingSurface( string path ) : ISurface
    {
        internal int Failures;

        public SurfaceId Id => new( "failure-proof" );

        public SurfaceTraits Traits => SurfaceTraits.AcceptsKeys;

        public bool WantsKeys => true;

        public bool Contains( Point2 point ) => false;

        public Claim ClaimPointer( Point2 point, MouseButton? button ) => Claim.None;

        public long? NextDeadline( long now ) => path == "tick" ? now : null;

        public Outcome Handle( InputEvent input )
        {
            if ( path == "tick" && input is Tick || path == "repeat" && input is KeyEvent { Repeat: true } )
            {
                Failures++;

                throw new IOException( path + " proof" );
            }

            return Outcome.Consumed;
        }

        public void Build( DisplayListBuilder builder, LayoutContext layout )
        {
            if ( path == "paint" )
            {
                Failures++;

                throw new IOException( "paint proof" );
            }
        }
    }
}
