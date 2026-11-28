using System.Text.Json;
using System.Text.Json.Serialization;

namespace SharpMarker.Diagnostics;

// Source-linked into the preview: no tooling assembly enters the application dependency graph.
internal static class MacSmokeProtocol
{
    internal const string Option = "--smoke-probe";

    internal const string ProfileOption = "--profile";

    internal const string OutputOption = "--output";

    internal const string HomeDirectory = "home";

    internal const string ProfileDirectory = "profile";

    internal const string ArtifactDirectory = "artifacts";

    internal const string Prepare = "prepare";

    internal const string Verify = "verify";

    internal const string Checkpoint = "checkpoint";

    internal const string Recover = "recover";

    internal const string Screen = "screen";

    internal const string Pass = "pass";

    internal const string Fail = "fail";

    internal const string Skip = "skip";

    internal const string Draw = "draw-history";

    internal const string ToolbarSave = "toolbar-save";

    internal const string SessionSave = "session-save";

    internal const string ToolbarRead = "toolbar-relaunch";

    internal const string SessionRead = "session-relaunch";

    internal const string Png = "export-png";

    internal const string Pdf = "export-pdf";

    internal const string Svg = "export-svg";

    internal const string ImportPdf = "import-pdf";

    internal const string Replay = "replay-gif";

    internal const string Settings = "settings";

    internal const string RecoveryReady = "recovery-checkpoint";

    internal const string RecoveryRead = "recovery-relaunch";

    internal const string Capture = "screen-capture";

    internal const string Text = "screen-text";

    internal const string Colour = "screen-colour";

    internal const string Recording = "screen-recording";

    internal const string SessionFile = "smoke.wayscriber";

    internal const string PngFile = "ink.png";

    internal const string PdfFile = "ink.pdf";

    internal const string SvgFile = "ink.svg";

    internal const string ReplayFile = "replay.gif";

    internal const string InputImage = "input.png";

    internal const string InputPdf = "input.pdf";

    internal const string Expected = "expected.json";

    internal const string RecoveryExpected = "recovery-expected.json";

    internal const string Result = "result.json";

    internal const int TimeoutSeconds = 90;

    /// <summary>The Settings app shuts down with this code when its owner pipe closes (PickerOwner.End), on every platform.</summary>
    internal const int OwnerEndedExitCode = 1;

    internal static readonly string[] Steps =
    [
        Draw, ToolbarSave, SessionSave, ToolbarRead, SessionRead, Png, Pdf, Svg, ImportPdf, Replay,
        Settings, RecoveryReady, RecoveryRead, Capture, Text, Colour, Recording
    ];

    internal static string[] PhaseSteps( string phase ) => phase switch
    {
        Prepare => [Draw, ToolbarSave, SessionSave],
        Verify => [ToolbarRead, SessionRead, Png, Pdf, Svg, ImportPdf, Replay],
        Checkpoint => [RecoveryReady],
        Recover => [RecoveryRead],
        Screen => [Capture, Text, Colour, Recording],
        _ => throw new ArgumentException( "Unknown smoke phase: " + phase )
    };

    internal static string Encode( MacSmokeEvent item ) => JsonSerializer.Serialize( item, MacSmokeJson.Default.MacSmokeEvent );

    internal static MacSmokeEvent Decode( string line )
    {
        var item = JsonSerializer.Deserialize( line, MacSmokeJson.Default.MacSmokeEvent );
        if ( item is null )
        {
            throw new InvalidDataException( "Empty smoke event." );
        }

        return item;
    }
}

internal sealed record MacSmokeEvent( string Step, string Status, string Reason, string[]? Artifacts = null, int Width = 0, int Height = 0 );

[JsonSourceGenerationOptions( PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase )]
[JsonSerializable( typeof( MacSmokeEvent ) )]
internal sealed partial class MacSmokeJson : JsonSerializerContext;
