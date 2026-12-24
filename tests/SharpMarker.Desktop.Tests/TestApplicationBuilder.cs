using Avalonia;
using Avalonia.Headless;

[assembly: AvaloniaTestApplication( typeof( SharpMarker.Desktop.Tests.TestApplicationBuilder ) )]

namespace SharpMarker.Desktop.Tests;

/// <summary>The headless Avalonia application each preview test suite runs in, with Skia drawing real pixels.</summary>
public static class TestApplicationBuilder
{
    public static AppBuilder BuildAvaloniaApp( ) => AppBuilder
        .Configure<Application>( )
        .UseSkia( )
        .UseHeadless( new( ) { UseHeadlessDrawing = false } );
}
