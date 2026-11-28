using System.Reflection;
using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Platform.Wayland;

namespace SharpMarker.App.Tests;

[Collection( "Native overlay" )]
public sealed class ShowingTouchSettingsTests
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;

    [Theory]
    [InlineData( FingerDrawing.Always, FingerDrawingMode.Always )]
    [InlineData( FingerDrawing.UnlessPenNearby, FingerDrawingMode.UnlessPenNearby )]
    [InlineData( FingerDrawing.Never, FingerDrawingMode.UnlessPenNearby )]
    public void TouchAdmissionMapsPersistedModesAndReloadWaitsForTheNextOpen( FingerDrawing mode, FingerDrawingMode expected )
    {
        using var daemon = new DaemonControlTests.Daemon( prepare: ( _, store ) =>
        {
            var config = store.Load( ).Config;
            Assert.True( store.Save( config with { Touch = new( ) { FingerDrawing = mode } } ).Success );
        } );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        Assert.Equal( expected, Admission( daemon ) );

        var paths = ( AppPaths ) daemon.Field( "_paths" )!;
        var store = new ConfigurationStore( paths );
        var config = store.Load( ).Config;
        var next = mode == FingerDrawing.Always ? FingerDrawing.Never : FingerDrawing.Always;
        Assert.True( store.Save( config with { Touch = new( ) { FingerDrawing = next } } ).Success );
        daemon.Handle( new ConfigChanged( store.Load( ) ) );
        Assert.Equal( next, daemon.Controller.State.Config.Touch.FingerDrawing );
        Assert.Equal( expected, Admission( daemon ) );

        daemon.Hide( );
        daemon.ApplyLifecycleWithoutCompositor( );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        Assert.Equal( next == FingerDrawing.Always ? FingerDrawingMode.Always : FingerDrawingMode.UnlessPenNearby, Admission( daemon ) );
    }

    private static FingerDrawingMode Admission( DaemonControlTests.Daemon daemon )
    {
        var connection = typeof( WaylandOverlayRuntime ).GetField( "_connection", Flags )!.GetValue( daemon.Overlay );

        return ( FingerDrawingMode ) connection!.GetType( ).GetProperty( "FingerDrawing", Flags )!.GetValue( connection )!;
    }
}
