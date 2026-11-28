using global::Wayland;
using SharpMarker.TestSupport;
using XdgActivation;

namespace SharpMarker.Platform.Tests;

public sealed class GeneratedWaylandBindingsTests
{
    [Fact]
    public void ZeroArgumentEvents_AreGenerated( )
    {
        var releaseMethod = typeof( WlBuffer.IEvents ).GetMethod( "OnRelease" );
        var pointerFrameMethod = typeof( WlPointer.IEvents ).GetMethod( "OnFrame" );

        Assert.NotNull( releaseMethod );
        Assert.Empty( releaseMethod.GetParameters( ) );
        Assert.NotNull( pointerFrameMethod );
        Assert.Empty( pointerFrameMethod.GetParameters( ) );
    }

    [Fact]
    public void XdgActivationBinding_ExposesOneShotActivationRequest( )
    {
        var activation = typeof( XdgActivationV1 ).GetMethod( "Activate", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic );

        Assert.NotNull( activation );
        Assert.Equal( [typeof( string ), typeof( WlSurface )], activation
            .GetParameters( )
            .Select( parameter => parameter.ParameterType ) );
    }
}
