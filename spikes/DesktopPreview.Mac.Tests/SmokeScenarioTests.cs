using Avalonia.Headless.XUnit;
using SharpMarker.Diagnostics;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class SmokeScenarioTests
{
    [Fact]
    public void SmokeRequiresItsExplicitIsolatedPathsAndRefusesOrdinaryOptions( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var home = directory.File( "home" );
        string[] args = ["--smoke-probe", "prepare", "--profile", directory.File( "profile" ), "--output", directory.File( "artifacts" )];
        var options = PreviewSmokeOptions.Parse( args, home );

        Assert.Equal( "prepare", options.Phase );
        Assert.Equal( directory.File( "profile" ), options.Profile );
        Assert.Throws<ArgumentException>( ( ) => PreviewSmokeOptions.Parse( [.. args, "--windowed"], home ) );
        Assert.Throws<ArgumentException>( ( ) => PreviewSmokeOptions.Parse( args, directory.File( "real-home" ) ) );
        Assert.Throws<ArgumentException>( ( ) => PreviewSmokeOptions.Parse( ["--smoke-probe", "prepare"], home ) );
    }

    [AvaloniaFact]
    public async Task DiagnosticDrawingUsesInputAndRestoresAllThreeKindsThroughHistory( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        await using var scenario = new PreviewSmokeScenario( Options( directory, "prepare" ), _ => { }, time: new ReadinessTestTime( ) );
        await scenario.RunAsync( );

        var shapes = scenario.Session.Controller.State.Scene.Shapes;
        Assert.Equal( 4, shapes.Length );
        Assert.Contains( shapes, shape => shape is SharpMarker.Domain.StrokeShape );
        Assert.Contains( shapes, shape => shape is SharpMarker.Domain.RectangleShape );
        Assert.Contains( shapes, shape => shape is SharpMarker.Domain.TextShape );
        Assert.Contains( shapes, shape => shape is SharpMarker.Domain.ImageShape );
    }

    [AvaloniaFact]
    public async Task CleanRelaunchReadsToolbarPositionShapesAssetsAndRealExportFiles( )
    {
        if ( !OperatingSystem.IsMacOS( ) )
        {
            Assert.Skip( "The smoke PDF import/export checks use CoreGraphics on macOS." );
        }

        using var directory = new PreviewTemporaryDirectory( );
        var events = new List<MacSmokeEvent>( );
        await RunPhase( directory, "prepare", events );
        await RunPhase( directory, "verify", events );

        Assert.Equal( MacSmokeProtocol.PhaseSteps( "prepare" ).Concat( MacSmokeProtocol.PhaseSteps( "verify" ) ), events.Select( item => item.Step ) );
        Assert.All( events.Where( item => item.Step != "replay-gif" ), item => Assert.Equal( "pass", item.Status ) );
        Assert.All( events, item => Assert.False( string.IsNullOrWhiteSpace( item.Reason ) ) );
        Assert.True( File.Exists( directory.File( "artifacts/ink.png" ) ) );
        Assert.True( File.Exists( directory.File( "artifacts/ink.pdf" ) ) );
        Assert.True( File.Exists( directory.File( "artifacts/ink.svg" ) ) );
    }

    [AvaloniaFact]
    public async Task RecoveryPhaseRestoresTheCheckpointAsUnsavedInk( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var events = new List<MacSmokeEvent>( );
        await RunPhase( directory, "checkpoint", events );
        await using var recovered = new PreviewSmokeScenario( Options( directory, "recover" ), events.Add );
        await recovered.RunAsync( );

        Assert.True( recovered.Session.HasChanges );
        Assert.Equal( 3, recovered.Session.Controller.State.Scene.Shapes.Length );
        Assert.Equal( ["recovery-checkpoint", "recovery-relaunch"], events.Select( item => item.Step ) );
        Assert.All( events, item => Assert.Equal( "pass", item.Status ) );
    }

    private static async Task RunPhase( PreviewTemporaryDirectory directory, string phase, List<MacSmokeEvent> events )
    {
        await using var scenario = new PreviewSmokeScenario( Options( directory, phase ), events.Add, time: new ReadinessTestTime( ) );
        await scenario.RunAsync( );
    }

    private static PreviewSmokeOptions Options( PreviewTemporaryDirectory directory, string phase ) =>
        new( phase, directory.File( "profile" ), directory.File( "artifacts" ) );
}
