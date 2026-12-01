using Avalonia.Controls;
using Avalonia.Headless.XUnit;

namespace SharpMarker.Configurator.Tests;

[Trait( "Category", "WindowsKnownFailure" )]
public sealed class CaptureFilenameExampleTests
{
    [AvaloniaFact]
    public async Task ExampleFollowsTypingAndExplainsAnUnknownPlaceholder( )
    {
        await PresetsTestHost.Run( async host =>
        {
            var field = FieldNames.Of( "capture", "filenameTemplate" );
            host.Type( field, "{board} {page}" );
            await AboutWindowTests.Settle( );
            Assert.Equal( "Saves as ~/Pictures/Whiteboard p2.png", host.Text( "capture_filenameTemplate_example" ) );
            host.Type( field, "{unknown}" );
            await AboutWindowTests.Settle( );
            Assert.Equal( "Unknown file-name placeholder: {unknown}", host.Text( "capture_filenameTemplate_example" ) );
        }, section: "capture" );
    }
}
