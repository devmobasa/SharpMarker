using System.Collections.Immutable;
using Avalonia.Headless.XUnit;
using SharpMarker.Diagnostics;
using SharpMarker.Platform.Mac;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class SmokeScreenScenarioTests
{
    [AvaloniaFact]
    public async Task AbsentScreenPermissionProducesFourFailuresWithoutStartingAcquisition( )
    {
        using var files = PreviewTemporaryDirectory.ForExports( );
        var capture = new FakeMacCaptureBackend { Granted = false };
        var recording = new RecordingTestBackend( );
        var screen = new PreviewSmokeScreen( capture, new Catalog( ), recording );
        var events = new List<MacSmokeEvent>( );
        var options = new PreviewSmokeOptions( "screen", files.File( "profile" ), files.File( "artifacts" ) );
        await using var scenario = new PreviewSmokeScenario( options, events.Add, screen: screen );
        await scenario.RunAsync( );

        Assert.Equal( ["screen-capture", "screen-text", "screen-colour", "screen-recording"], events.Select( item => item.Step ) );
        Assert.All( events, item => Assert.Equal( "fail", item.Status ) );
        Assert.All( events, item => Assert.Contains( "Screen Recording", item.Reason, StringComparison.Ordinal ) );
        Assert.False( scenario.Passed );
        Assert.Equal( 0, capture.Captures );
        Assert.Equal( 0, capture.Requests );
        Assert.Equal( 0, recording.Permissions );
    }

    [AvaloniaFact]
    public async Task ExplicitScreenPhaseExercisesFourCommandsWithoutPermissionOrClipboardSideEffects( )
    {
        using var files = PreviewTemporaryDirectory.ForExports( );
        var pixels = new byte[PreviewSizes.Width * PreviewSizes.Height * PreviewSizes.BytesPerPixel];
        Array.Fill( pixels, byte.MaxValue );
        var capture = new FakeMacCaptureBackend
        {
            Result = new( new( DisplayId, PreviewSizes.Width, PreviewSizes.Height, pixels.ToImmutableArray( ) ) )
        };
        var recording = new RecordingTestBackend( );
        var screen = new PreviewSmokeScreen( capture, new Catalog( ), recording );
        var recognizer = new TestTextRecognizer { Result = new( "synthetic private text" ) };
        var events = new List<MacSmokeEvent>( );
        var options = new PreviewSmokeOptions( "screen", files.File( "profile" ), files.File( "artifacts" ) );
        await using var scenario = new PreviewSmokeScenario( options, events.Add, screen: screen, recognizer: recognizer, time: new ReadinessTestTime( ) );
        await scenario.RunAsync( );

        Assert.Equal( ["screen-capture", "screen-text", "screen-colour", "screen-recording"], events.Select( item => item.Step ) );
        Assert.All( events, item => Assert.True( item.Status == "pass", item.Reason ) );
        Assert.DoesNotContain( events, item => item.Reason.Contains( "synthetic private text", StringComparison.Ordinal ) );
        Assert.Equal( 3, capture.Captures );
        Assert.Equal( 0, capture.Requests );
        Assert.Equal( 0, recording.Permissions );
        Assert.Equal( 1, recording.Stream.Stops );
        Assert.True( File.Exists( files.File( "artifacts/screen.png" ) ) );
        Assert.True( File.Exists( files.File( "artifacts/screen.mp4" ) ) );
    }

    private sealed class Catalog : IMacCaptureCatalog
    {
        public MacDesktopSnapshot Read( ) => new(
            [new( DisplayId, new( 0, 0, PreviewSizes.Width, PreviewSizes.Height ), PreviewSizes.Width, PreviewSizes.Height )], [], 0 );
    }

    private const uint DisplayId = 7;
}
