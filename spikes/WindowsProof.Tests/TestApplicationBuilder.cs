using Avalonia;
using Avalonia.Headless;

[assembly: AvaloniaTestApplication( typeof( SharpMarker.WindowsProof.Tests.TestApplicationBuilder ) )]

namespace SharpMarker.WindowsProof.Tests;

public static class TestApplicationBuilder
{
    public static AppBuilder BuildAvaloniaApp( ) => AppBuilder
        .Configure<Application>( )
        .UseSkia( )
        .UseHeadless( new( ) { UseHeadlessDrawing = false } );
}
