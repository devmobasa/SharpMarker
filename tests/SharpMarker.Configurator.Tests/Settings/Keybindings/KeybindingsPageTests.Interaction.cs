using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using SharpMarker.Config;
using static SharpMarker.Configurator.Tests.HyprlandTestBinds;
using static SharpMarker.Configurator.Tests.KeybindingEditorTests;

namespace SharpMarker.Configurator.Tests;

/// <summary>The page asks about one thing at a time: a recording, Find by shortcut, an editor or a panel each end the one open before them.</summary>
public sealed partial class KeybindingsPageTests
{
    private static string OfPen( string prefix ) => KeybindingNames.Of( prefix, CommandIds.ToolPen );

    private static string OfEraser( string prefix ) => KeybindingNames.Of( prefix, CommandIds.ToolEraser );

    [AvaloniaFact]
    public async Task EachInteractionEndsTheOneOpenBeforeIt( )
    {
        await Run( async host =>
        {
            // a recording, then Edit as text on another row
            host.Click( OfPen( KeybindingNames.Add ) );
            Assert.True( host.Shows( OfPen( KeybindingNames.Recorder ) ) );
            Assert.True( host.Page.IsRecording );

            host.Click( OfEraser( KeybindingNames.EditText ) );

            Assert.False( host.Shows( OfPen( KeybindingNames.Recorder ) ) );
            Assert.True( host.Shows( KeybindingNames.Of( KeybindingNames.Chip, CommandIds.ToolPen, 0 ) ) );
            Assert.True( host.Shows( OfEraser( KeybindingNames.TextEditor ) ) );
            Assert.False( host.Page.IsRecording );

            // the editor, then Find by shortcut
            host.Click( KeybindingNames.Find );

            Assert.False( host.Shows( OfEraser( KeybindingNames.TextEditor ) ) );
            Assert.True( host.Shows( KeybindingNames.FindPrompt ) );
            Assert.True( host.Page.IsRecording );

            // Find again stops finding
            host.Click( KeybindingNames.Find );

            Assert.False( host.Shows( KeybindingNames.FindPrompt ) );
            Assert.False( host.Page.IsRecording );

            // finding, then a recording
            host.Click( KeybindingNames.Find );
            host.Click( OfPen( KeybindingNames.Add ) );

            Assert.False( host.Shows( KeybindingNames.FindPrompt ) );
            Assert.True( host.Shows( OfPen( KeybindingNames.Recorder ) ) );
            Assert.True( host.Page.IsRecording );

            // the conflict panel a recorded chord opens, then Edit as text on the same row
            host.Press( Key.K, RawInputModifiers.Control, PhysicalKey.K );
            Assert.True( host.Shows( OfPen( KeybindingNames.ConflictPanel ) ) );
            Assert.False( host.Page.IsRecording );

            host.Click( OfPen( KeybindingNames.EditText ) );

            Assert.False( host.Shows( OfPen( KeybindingNames.ConflictPanel ) ) );
            Assert.True( host.Shows( OfPen( KeybindingNames.TextEditor ) ) );

            // the editor, then a recording on the same row
            host.Click( OfPen( KeybindingNames.Add ) );

            Assert.False( host.Shows( OfPen( KeybindingNames.TextEditor ) ) );
            Assert.True( host.Shows( OfPen( KeybindingNames.Recorder ) ) );

            // the Hyprland warning a recorded chord opens, then Find by shortcut
            host.Press( Key.K, RawInputModifiers.Control | RawInputModifiers.Alt, PhysicalKey.K );
            Assert.True( host.Shows( OfPen( KeybindingNames.HyprlandWarning ) ) );

            host.Click( KeybindingNames.Find );

            Assert.False( host.Shows( OfPen( KeybindingNames.HyprlandWarning ) ) );
            Assert.True( host.Shows( KeybindingNames.FindPrompt ) );

            // finding, then a reveal from the window's search
            host.Page.Reveal( Palette );

            Assert.False( host.Shows( KeybindingNames.FindPrompt ) );
            Assert.False( host.Page.IsRecording );
            Assert.False( host.Document.Dirty );
            Assert.Equal( 0, host.Changes );
            await Task.CompletedTask;
        }, hyprland: Source( Reading( CtrlAltK ) ) );
    }
}
