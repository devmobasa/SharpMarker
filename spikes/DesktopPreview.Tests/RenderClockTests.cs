using Avalonia;
using Avalonia.Headless.XUnit;
using Avalonia.Rendering;
using Avalonia.Rendering.Composition;
using SharpMarker.AvaloniaHost;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class RenderClockTests
{
    [AvaloniaFact]
    public void CompositorStartsWithManagedTimingWhenTheNativeTimerCannotRegister( )
    {
        using var scope = AvaloniaLocator.EnterScope( );
        var native = new TestTimer { FailOnSubscribe = true };
        var managed = new TestTimer( );
        AvaloniaLocator.CurrentMutable.Bind<IRenderLoop>( ).ToConstant( RenderLoop.FromTimer( native ) );
        var error = Assert.Throws<InvalidOperationException>( ( ) => new Compositor( gpu: null ) );
        Assert.Equal( NativeFailure, error.Message );
        Assert.Equal( 1, native.Subscriptions );
        var services = new ManagedRenderServices( AvaloniaLocator.Current, ( ) => RenderLoop.FromTimer( managed ) );
        AvaloniaLocator.Current = services;
        _ = new Compositor( gpu: null );
        Assert.Equal( 1, managed.Subscriptions );
        Assert.Equal( 1, native.Subscriptions );
        managed.Tick = null;
    }

    [Fact]
    public void ResolverCachesOnlyItsRenderLoopAndPreservesOtherPlatformServices( )
    {
        var source = new AvaloniaLocator( );
        source.Bind<string>( ).ToConstant( "platform service" );
        var creations = 0;
        var resolver = new ManagedRenderServices( source, ( ) =>
        {
            creations++;

            return RenderLoop.FromTimer( new TestTimer( ) );
        } );
        var loop = resolver.GetService( typeof( IRenderLoop ) );
        Assert.NotNull( loop );
        Assert.Same( loop, resolver.GetService( typeof( IRenderLoop ) ) );
        Assert.Equal( 1, creations );
        Assert.Equal( "platform service", resolver.GetService( typeof( string ) ) );
        Assert.Null( resolver.GetService( typeof( IDisposable ) ) );
    }

    private sealed class TestTimer : IRenderTimer
    {
        private Action<TimeSpan>? _tick;

        internal bool FailOnSubscribe { get; init; }

        internal int Subscriptions { get; private set; }

        public bool RunsInBackground => false;

        public Action<TimeSpan>? Tick
        {
            get => _tick;
            set
            {
                if ( value is not null )
                {
                    Subscriptions++;
                    if ( FailOnSubscribe )
                    {
                        throw new InvalidOperationException( NativeFailure );
                    }
                }

                _tick = value;
            }
        }
    }

    private const string NativeFailure = "Avalonia.Native was not able to start the RenderTimer. Native error code is: -6661";
}
