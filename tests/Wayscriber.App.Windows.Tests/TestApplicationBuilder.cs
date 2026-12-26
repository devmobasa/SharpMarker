using Avalonia;
using Avalonia.Headless;

[assembly: AvaloniaTestApplication( typeof( Wayscriber.App.Windows.Tests.TestApplicationBuilder ) )]

namespace Wayscriber.App.Windows.Tests;

public static class TestApplicationBuilder
{
    public static AppBuilder BuildAvaloniaApp( ) => AppBuilder
        .Configure<Application>( )
        .UseSkia( )
        .UseHeadless( new( ) { UseHeadlessDrawing = false } );
}
