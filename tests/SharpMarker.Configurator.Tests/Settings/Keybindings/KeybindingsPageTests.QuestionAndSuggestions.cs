using Avalonia.Headless.XUnit;

namespace SharpMarker.Configurator.Tests;

/// <summary>
/// The reset question and the suggested shape keys are asked about like anything else on the page: whatever opens after them takes them
/// back, as it ends a recording or a panel.
/// </summary>
public sealed partial class KeybindingsPageTests
{
    [AvaloniaFact]
    public async Task ARecordingTakesBackTheResetQuestion( )
    {
        await Run( async host =>
        {
            host.Click( KeybindingNames.ResetAll );
            Assert.True( host.Shows( KeybindingNames.ResetQuestion ) );

            host.Click( OfPen( KeybindingNames.Add ) );

            Assert.True( host.Page.IsRecording );
            Assert.False( host.Shows( KeybindingNames.ResetQuestion ) );
            await Task.CompletedTask;
        }, Modified( ) );
    }

    [AvaloniaFact]
    public async Task TheResetQuestionAndTheSuggestedShapeKeysTakeEachOtherBack( )
    {
        await Run( async host =>
        {
            host.Click( DragKeybindingNames.Suggest );
            Assert.True( host.Shows( DragKeybindingNames.Apply ) );

            host.Click( KeybindingNames.ResetAll );
            Assert.True( host.Shows( KeybindingNames.ResetQuestion ) );
            Assert.False( host.Shows( DragKeybindingNames.Apply ) );

            host.Click( DragKeybindingNames.Suggest );
            Assert.True( host.Shows( DragKeybindingNames.Apply ) );
            Assert.False( host.Shows( KeybindingNames.ResetQuestion ) );
            await Task.CompletedTask;
        }, Modified( ) );
    }
}
