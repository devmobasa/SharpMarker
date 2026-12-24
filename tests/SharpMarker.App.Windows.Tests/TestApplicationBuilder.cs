using Avalonia;
using Avalonia.Headless;

[assembly: AvaloniaTestApplication( typeof( SharpMarker.App.Windows.Tests.TestApplicationBuilder ) )]

namespace SharpMarker.App.Windows.Tests;

public static class TestApplicationBuilder
{
    public static AppBuilder BuildAvaloniaApp( ) => AppBuilder
        .Configure<Application>( )
        .UseSkia( )
        .UseHeadless( new( ) { UseHeadlessDrawing = false } );
}
